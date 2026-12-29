using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Game;
using Transition = SpeedrunGym.Sequences.State.Transition;

namespace SpeedrunGym.Sequences;

/// <summary>
/// Tracks one pattern for all its observers. Patterns share input samples for a
/// control, but each machine owns its transitions, captures, deadline and feedback.
/// </summary>
internal sealed class StateMachine(int? length, bool feedback, TimeSpan? inputMargin = null, TimeSpan? landingMargin = null) {
    internal State Start { get; } = new(length);
    internal State End { get; } = new(0);
    private State Current { get => field ?? Start; set; }

    private readonly Deadline deadline = new();
    internal static bool Pending => Deadline.Pending;
    internal static void Tick(double now) => Deadline.Tick(now);
    private Action? expire;
    private GameEvent? last;
    private int done;
    private List<Feedback>? report;
    private (Transition Edge, GameEvent Action)? continuation;

    internal event Action? Cleared;
    internal bool Graded => feedback;
    internal TimeSpan? InputMargin => inputMargin;
    internal int? Remaining => Current == Start ? null : Current.Remaining;

    internal bool Uses(bool graded, TimeSpan? margin, TimeSpan? landing) =>
        feedback == graded && inputMargin == margin && landingMargin == landing;

    internal void Record(IReadOnlyList<Feedback> items, TimeSpan margin) {
        if (items.Count > 0) Feedback.Append(report ??= new(items.Count), items, margin, landingMargin);
    }

    // Keep the game subscriptions stable. Some sources, such as spear contact, need
    // to observe the windup before the transition listening for contact becomes active.
    private delegate IDisposable Subscribe(Action<object, GameEvent> receive, Action<Exception> error, Action<Result> end);
    private readonly Dictionary<object, Subscribe> sources = [];

    internal void Observe<T>(Observable<T> source) where T : GameEvent {
        if (sources.ContainsKey(source)) return;
        sources.Add(source, (receive, error, end) =>
            source.Subscribe(action => receive(source, action), error, end));
    }

    internal Observable<Progress<T>> Run<T>(Func<T> result) =>
        Observable.Create<Progress<T>>(observer => {
            void Recover(Exception error) {
                Reset();
                observer.OnErrorResume(error);
            }

            void Publish(Progress<T> progress, Feedback? reason = null) {
                if (feedback && (progress.IsComplete || reason != null))
                    progress = progress.Scored(report, reason);
                var next = continuation;
                Reset();
                if (progress.IsComplete && next is { } opening) Begin(opening.Edge, opening.Action);
                observer.OnNext(progress);
            }

            void Expire() {
                try { Publish(new(0, length), Current.Missing); }
                catch (Exception error) { Recover(error); }
            }

            Transition? Resolve(object source, GameEvent action) {
                var edge = Current.On(source);
                if (edge == null) return null;
                // Two streams can forward the same action, for example a wall jump and its attempt.
                if (action is GameAction && ReferenceEquals(last, action)) return null;

                // An input can arrive before the next game clock update. Only the clock
                // or the end of a chord's tick can close a wait before taking its edge.
                if (last != null && action.Time < last.Time) {
                    Reset();
                    observer.OnNext(new Progress<T>(0, length));
                } else if (deadline.Passed(action.Time) || ChangedChordTick(action)) {
                    Expire();
                } else {
                    return Current.Pending(edge.Slot) ? edge : null;
                }
                return Current.On(source);
            }

            void Receive(object source, GameEvent action) {
                if (Resolve(source, action) is not { } edge || observer.IsDisposed) return;
                if (edge.Target == Start) {
                    if (edge.Evaluate(action).Accepted) Expire();
                    return;
                }
                if (edge.BeginsAttempt) Reset();
                var decision = UnorderedButtons(action) ? Decision.Reject() : edge.Evaluate(action);
                if (!decision.Accepted) {
                    if (edge.BeginsAttempt || Current != Start || decision.Reason != null)
                        Publish(new(0, length), decision.Reason);
                    else Reset();
                    return;
                }

                if (edge.Continuation is { } opening) continuation = (opening, action);
                done++;
                var destination = edge.Target.Destination;
                if (destination == End) {
                    Publish(new(done, done, result()));
                    return;
                }
                Enter(destination, action);
                observer.OnNext(new Progress<T>(done, done + Remaining));
            }

            expire = Expire;
            return Listen(observer, Receive, Recover);
        }, rawObserver: true).Share();

    private bool ChangedChordTick(GameEvent action) =>
        Current is GroupState { IsChord: true } &&
        last is GameAction a && action is GameAction b && a.InputTick != b.InputTick;

    // InControl samples buttons together. Callback order within one sample cannot
    // establish which button the player pressed first.
    private bool UnorderedButtons(GameEvent action) =>
        Current is not GroupState && last is ButtonChange a && action is ButtonChange b && a.InputTick == b.InputTick;

    private void Begin(Transition opening, GameEvent action) {
        if (!opening.Evaluate(action).Accepted) {
            Reset();
            return;
        }
        done = 1;
        Enter(opening.Target, action);
    }

    private void Enter(State next, GameEvent action) {
        if (Current != next) {
            // Transfer timing before releasing the old wait so a buffered press survives.
            next.Watch(true);
            if (Current != Start) Current.Watch(false);
            Current = next;
        }
        last = action;
        deadline.Schedule(next.Deadline(action.Time), expire!);
    }

    internal void Reset() {
        deadline.Clear();
        if (Current != Start) Current.Watch(false);
        Current = Start;
        done = 0;
        last = null;
        continuation = null;
        report = null;
        Cleared?.Invoke();
    }

    private IDisposable Listen<T>(Observer<Progress<T>> observer, Action<object, GameEvent> receive, Action<Exception> error) {
        int remaining = sources.Count;
        void Complete(Result result) {
            if (result.IsFailure || --remaining == 0) observer.OnCompleted(result);
        }

        var subscriptions = Disposable.CreateBuilder();
        subscriptions.Add(Disposable.Create(() => {
            expire = null;
            Reset();
        }));
        try {
            foreach (var subscribe in sources.Values) {
                subscriptions.Add(subscribe(receive, error, Complete));
                if (observer.IsDisposed) break;
            }
        } catch (Exception failure) {
            observer.OnCompleted(Result.Failure(failure));
        }
        return subscriptions.Build();
    }
}
