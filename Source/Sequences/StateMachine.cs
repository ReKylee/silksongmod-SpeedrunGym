using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

/// <summary>
/// Routes a confirmed action through the current node. Each callback can take at most one edge.
/// </summary>
internal sealed class StateMachine(int? length, bool feedback, TimeSpan? inputMargin = null, TimeSpan? landingMargin = null) {
    // Only pending waits have a deadline. One game-thread check covers all recognizers.
    private static readonly SortedList<(double Due, int Id), Action> waiting = new();
    private static int nextId;
    private readonly int id = nextId++;
    private Action? reset;

    /// <summary>
    /// Discard the current match without dropping the subscriptions or reporting a missed input.
    /// </summary>
    internal void Reset() => reset?.Invoke();

    internal bool Graded => feedback;

    internal bool Uses(bool graded, TimeSpan? margin, TimeSpan? landing) =>
        feedback == graded && inputMargin == margin && landingMargin == landing;

    internal static bool Pending => waiting.Count != 0;

    internal static void Tick(double now) {
        while (Pending && waiting.Keys[0].Due < now) waiting.Values[0]();
    }

    internal class Node(int? remaining, TimeSpan timeout = default) {
        private Feedback.Correction? missing;

        internal virtual int? Remaining { get; } = remaining;
        internal TimeSpan ActionTimeout { get; } = timeout;

        // A group can share one deadline while a shorter local timeout still applies.
        // Only the first wait sets it. Later waits keep the same clock, even on a branch.
        internal Window? Limit { get; set; }
        internal double Deadline(double now) {
            double local = ActionTimeout.DeadlineAfter(now);
            return Limit == null ? local : Math.Min(local, Limit.Deadline(this, now));
        }
        internal Dictionary<object, Transition> Outgoing { get; } = new();
        internal virtual Feedback.Correction? Missing => missing;

        internal virtual void Expect(Feedback.Correction correction) => SetHint(ref missing, correction);

        protected static void SetHint(ref Feedback.Correction? hint, Feedback.Correction correction) {
            if (hint != null && hint != correction)
                throw new InvalidOperationException("Give alternatives a shared correction until a branch is chosen.");
            hint = correction;
        }

        internal virtual void Add(object source, Transition edge) {
            if (!Outgoing.TryAdd(source, edge))
                throw new InvalidOperationException("Two transitions use the same action. Each input must have one destination.");
        }

        internal void Watch(bool waiting, int? slot = null) {
            foreach (var edge in Outgoing.Values) {
                if (slot != null && edge.Slot != slot) continue;
                if (this is ActionGroup group && group.HasCaptured(edge.Slot)) continue;
                edge.Timing?.Watch(waiting);
            }
        }
    }

    internal sealed class Window(Node first, TimeSpan duration, Window? outer) {
        private double due;

        internal double Deadline(Node wait, double now) {
            if (wait == first)
                due = Math.Min(duration.DeadlineAfter(now), outer?.Deadline(wait, now) ?? double.PositiveInfinity);
            return due;
        }
    }

    internal readonly record struct Transition(Node Target, Func<GameEvent, bool> TryAccept,
        InputTiming? Timing, int Slot = 0);

    // Distinct hooks can emit the same event type. Route by the original stream,
    // even when several occurrences in the pattern listen to it.
    private delegate IDisposable Subscribe(Action<object, GameEvent> advance, Action<Exception> recover, Action<Result> complete);
    private readonly Dictionary<object, Subscribe> sources = [];
    private readonly Node start = new(length);
    private readonly Node finish = new(0);
    private Node? superseded;
    private object? repeatSource;
    private Node Current { get => field ?? start; set; }
    internal int? Remaining => Current == start ? null : Current.Remaining;
    private List<Action<List<Feedback>>>? assessments;
    private Feedback? rejection;
    private TimeSpan margin = inputMargin ?? TimeSpan.FromMilliseconds(60);
    internal event Action? Cleared;

    private bool IsBoundary(Node target) => target == start || target == superseded;

    internal void Rejected<T>(Node target, T value, Func<T, Feedback?> explain) {
        if (feedback && !IsBoundary(target)) rejection = explain(value);
    }

    internal void Bind<T>(Connect<T> bind, Node from, Node to, TimeSpan timeout,
        Func<T, bool> accept, Pattern<T> pattern) {
        // Cancellation boundaries are never scored actions.
        if (!feedback || IsBoundary(to)) {
            bind(this, from, to, timeout, accept);
            return;
        }

        if (from != start && pattern.Missing is { } missing) from.Expect(missing);
        var inherited = margin;
        // Player settings override a sequence's default. Nested actions can still set a local tolerance.
        margin = from == start && to == finish && inputMargin.HasValue
            ? inputMargin.Value : pattern.Margin ?? inherited;
        if (pattern.Feedback is { } describe) {
            T captured = default!;
            bool matched = false;
            bind(this, from, to, timeout, value => {
                captured = value;
                matched = true;
                return accept(value);
            });

            // Bind children first. Only the selected branch contributes to the final report.
            var tolerance = margin;
            (assessments ??= []).Add(report => {
                if (matched) Feedback.Append(report, describe(captured), tolerance, landingMargin);
            });
            Cleared += () => {
                matched = false;
                captured = default!;
            };
        } else {
            bind(this, from, to, timeout, accept);
        }
        margin = inherited;
    }

    private IReadOnlyList<Feedback> Evaluate() {
        if (assessments == null) return [];
        var report = new List<Feedback>(assessments.Count);
        foreach (var assess in assessments) assess(report);
        return report;
    }

    internal void Connect<T>(Node from, Node to, Observable<T> source, Func<T, bool> tryAccept, InputTiming? timing)
        where T : GameEvent {
        // A guard can depend on readiness even when a pin is the only listener.
        from.Add(source, new(to, action => tryAccept((T)action), IsBoundary(to) ? null : timing));
        if (sources.ContainsKey(source)) return;
        sources.Add(source, (advance, recover, complete) =>
            source.Subscribe(action => advance(source, action), recover, complete));
    }

    internal void CancelOn(Node from, Connect<GameEvent> boundary, TimeSpan timeout, bool silent) {
        if (from == start) return;
        var target = silent ? superseded ??= new Node(0) : start;
        boundary(this, from, target, timeout, _ => true);
    }

    internal void Limit(Node from, TimeSpan duration) {
        if (from == start || from is ActionGroup || from.Outgoing.Count != 0)
            throw new InvalidOperationException("Set FinishWithin on the whole follow-up after its opening action.");
        from.Limit = new Window(from, duration, from.Limit);
    }

    internal void RepeatFrom(Node from, Node to, object source) {
        // A nested pattern runs once inside its parent.
        if (from != start || to != finish) return;
        if (!start.Outgoing.TryGetValue(source, out var first) || first.Target == finish || first.Target is ActionGroup)
            throw new InvalidOperationException("The shared action must open a multi-action sequence.");
        repeatSource = source;
    }

    /// <summary>
    /// Subscribe once to each distinct source. Expiry and input both run on the game thread.
    /// </summary>
    internal Observable<Progress<T>> Compile<T>(Pattern<T> pattern) {
        T? result = default;
        pattern.Connect(this, start, finish, Pattern.DefaultActionTimeout, value => {
            result = value;
            return true;
        });
        bool uniqueOpener = pattern.RestartOnOpener && start.Outgoing.Count == 1;

        return Observable.Create<Progress<T>>(observer => {
            GameEvent? last = null;
            GameEvent? nextStart = null;
            int done = 0;
            double due = 0;
            Action? expire = null;

            void MoveTo(Node next, GameEvent? action = null) {
                if (Current != start) waiting.Remove((due, id));
                if (next != Current) {
                    // The press and its confirmed action can share a continuous wait.
                    if (next != start) next.Watch(true);
                    if (Current != start) Current.Watch(false);
                    Current = next;
                }
                last = action;
                if (action == null) return;
                due = Current.Deadline(action.Time);
                waiting.Add((due, id), expire ??= Expire);
            }

            void Clear() {
                MoveTo(start);
                done = 0;
                result = default;
                nextStart = null;
                rejection = null;
                Cleared?.Invoke();
            }

            void StartNext() {
                var opener = nextStart;
                Clear();
                if (opener == null || repeatSource == null) return;

                // A shared input can open a new attempt even if the last pair failed
                // its guard or another member of the final group never arrived.
                var first = start.Outgoing[repeatSource];
                if (!first.TryAccept(opener)) {
                    Clear();
                    return;
                }
                done = 1;
                MoveTo(first.Target, opener);
            }

            void Cancel() {
                Clear();
                observer.OnNext(new Progress<T>(0, length));
            }

            void Interrupt(bool missingInput = true) {
                bool pending = Current != start;
                var reason = missingInput ? Current.Missing : rejection;
                // A missed follow-up doesn't erase an earlier timing or direction mistake.
                IReadOnlyList<Feedback> report = reason switch {
                    null => [],
                    _ when missingInput && assessments != null => [.. Evaluate(), reason],
                    _ => [reason]
                };
                StartNext();
                if (pending || reason != null) observer.OnNext(new Progress<T>(0, length) {
                    Outcome = reason switch {
                        null => null,
                        Feedback.Blocked => Outcome.Observed,
                        _ => Outcome.Missed
                    },
                    Feedback = report
                });
            }

            void Recover(Exception error) {
                Clear();
                observer.OnErrorResume(error);
            }

            // The game clock invokes this outside R3's observer error handling.
            void Expire() {
                try { Interrupt(); }
                catch (Exception error) { Recover(error); }
            }

            void CompleteMatch() {
                var report = Evaluate();
                var progress = new Progress<T>(done, done, result) {
                    Outcome = feedback ? Feedback.Grade(report) : null,
                    Feedback = report
                };
                StartNext();
                observer.OnNext(progress);
            }

            void Advance(object source, GameEvent action) {
                if (last != null && action.Time < last.Time) Cancel();
                // The shared opener has its own deadline, which can also have elapsed.
                while (last != null && action.Time > due) Interrupt();
                if (last != null && ChordEnded(Current, last, action)) Interrupt();

                // Either button can restart an opening chord until the next action is confirmed.
                if (Current != start && pattern.RestartOnOpener && !uniqueOpener &&
                    start.Outgoing.TryGetValue(source, out var opening) &&
                    opening.Target is ActionGroup { SameTick: true } chord && chord.End == Current)
                    Interrupt();
                if (observer.IsDisposed) return;

                if (!Current.Outgoing.TryGetValue(source, out var edge)) {
                    // A unique opener starts a fresh attempt. Unrelated actions are ignored.
                    if (!uniqueOpener || Current == start || !start.Outgoing.TryGetValue(source, out edge)) return;
                    Interrupt();
                    if (observer.IsDisposed) return;
                }

                // A boundary on one member stops applying as soon as that member arrives.
                if (Current is ActionGroup group && group.HasCaptured(edge.Slot)) return;
                if (edge.Target == start) {
                    if (edge.TryAccept(action)) Interrupt();
                    return;
                }
                if (edge.Target == superseded) {
                    if (Current == start || !edge.TryAccept(action)) return;
                    Cancel();
                    if (observer.IsDisposed || !uniqueOpener || !start.Outgoing.TryGetValue(source, out edge)) return;
                }

                var target = edge.Target;
                if (source == repeatSource && ((target as ActionGroup)?.End ?? target) == finish)
                    nextStart = action;
                if (!TimingFits(Current, last, action) || !edge.TryAccept(action)) {
                    // A rejected action still happened. It cannot justify a missing-input hint.
                    Interrupt(missingInput: false);
                    return;
                }

                done++;
                if (target is ActionGroup { IsComplete: true } completed) target = completed.End;
                if (target == finish) {
                    CompleteMatch();
                    return;
                }

                MoveTo(target, action);
                observer.OnNext(new Progress<T>(done, done + Remaining));
            }

            return Listen(observer, Advance, Recover, Clear);
        }, rawObserver: true).Share();
    }

    private IDisposable Listen<T>(Observer<Progress<T>> observer, Action<object, GameEvent> advance,
        Action<Exception> recover, Action clear) {
        int remaining = sources.Count;
        void Complete(Result result) {
            if (result.IsFailure || --remaining == 0) observer.OnCompleted(result);
        }

        reset = clear;
        var subscriptions = Disposable.CreateBuilder();
        subscriptions.Add(Disposable.Create(() => {
            reset = null;
            clear();
        }));
        try {
            foreach (var subscribe in sources.Values) {
                subscriptions.Add(subscribe(advance, recover, Complete));
                if (observer.IsDisposed) break;
            }
        } catch (Exception error) {
            // Completion also disposes hooks already connected before a later hook failed.
            observer.OnCompleted(Result.Failure(error));
        }
        return subscriptions.Build();
    }

    private static bool ChordEnded(Node current, GameEvent last, GameEvent action) =>
        current is ActionGroup { SameTick: true } && last is GameAction previous &&
        action is GameAction next && previous.InputTick != next.InputTick;

    private static bool TimingFits(Node current, GameEvent? last, GameEvent action) {
        if (action is not GameAction next || last is not GameAction previous) return true;
        if (current is ActionGroup { SameTick: true }) return true;
        // A raw input and its resulting action run in different phases of one update.
        return next.InputTick != previous.InputTick || (previous is ButtonChange) != (next is ButtonChange);
    }
}
