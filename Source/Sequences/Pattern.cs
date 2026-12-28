using System;
using System.Collections.Generic;
using System.Linq;
using R3;
using SpeedrunGym.Game;
using SpeedrunGym.Inputs;
using Node = SpeedrunGym.Sequences.StateMachine.Node;

namespace SpeedrunGym.Sequences;

/// <summary>
/// Progress belongs to one running recognizer. Only the final transition supplies the match.
/// </summary>
internal readonly record struct Progress<T>(int Done, int? Total, T? Match = default) {
    internal bool IsComplete => Done > 0 && Done == Total;
    /// <summary>
    /// Only scored attempts produce an outcome. Pins can still complete the pattern.
    /// </summary>
    internal Outcome? Outcome { get; init; }
    internal IReadOnlyList<Feedback> Feedback { get; init; } = [];
}

// Binding runs once per occurrence, so using the same definition twice never shares captures.
internal delegate void Connect<out T>(StateMachine machine, Node start, Node end, TimeSpan timeout, Func<T, bool> accept);

/// <summary>
/// A catalog mixes patterns with different results. Pass each update to its listener
/// with the original capture type, including matches that do not produce a grade.
/// </summary>
internal interface IProgressListener {
    IDisposable Listen<T>(Observable<Progress<T>> updates);
}

/// <summary>
/// The common operations on a pattern whose result type is known only at subscription.
/// </summary>
internal interface IPattern {
    int? Length { get; }
    IEnumerable<Prompt> Prompts { get; }
    IDisposable Subscribe(StateMachine machine, IProgressListener listener);
}

// Covariance lets different event types cancel the same wait without losing their guards.
internal interface IPattern<out T> : IPattern {
    void Connect(StateMachine machine, Node start, Node end, TimeSpan timeout, Func<T, bool> accept);
}

/// <summary>
/// A query describes the inputs to recognize. Its select clause names the captures exposed to a parent.
/// </summary>
internal record Pattern<T> : IPattern<T> {
    private Connect<T> Bind { get; init; }

    internal Pattern(int? length, Connect<T> bind) {
        Length = length;
        Bind = bind;
    }

    public int? Length { get; }
    public IEnumerable<Prompt> Prompts {
        get;
        init => field = Prompt.Confirm(value, Length);
    } = [];

    /// <summary>
    /// Feedback for this capture only. Replacing it leaves child patterns intact.
    /// </summary>
    internal Func<T, Feedback[]>? Feedback { get; init; }

    /// <summary>
    /// When this is the whole sequence, a repeated opening action normally starts a new attempt.
    /// Keep the first capture when the game can repeat the callback during the same action.
    /// </summary>
    internal bool RestartOnOpener { get; init; } = true;

    /// <summary>
    /// Offer this correction if the player reaches this wait but never completes it.
    /// Unmarked prefixes are silent since they may also be ordinary movement.
    /// </summary>
    internal Feedback.Correction? Missing { get; init; }

    /// <summary>
    /// Allowed input delay. Nested patterns inherit it unless they set their own.
    /// </summary>
    internal TimeSpan? Margin {
        get;
        init => field = value < TimeSpan.Zero ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    /// <summary>
    /// Maximum wait between consecutive actions. Unset patterns inherit the enclosing timeout.
    /// </summary>
    internal TimeSpan? Timeout {
        get;
        init {
            if (value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value));
            if (value != null && Length == 1)
                throw new InvalidOperationException("A timeout requires at least two actions.");
            field = value;
        }
    }

    /// <summary>
    /// All actions in this part must finish within one interval after the preceding action.
    /// Apply the limit to a follow-up as a whole, before splitting into alternatives.
    /// </summary>
    internal TimeSpan? FinishWithin {
        get;
        init => field = value <= TimeSpan.Zero ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    private TimeSpan ActionTimeout(TimeSpan fallback) => Timeout ?? FinishWithin ?? fallback;

    public void Connect(StateMachine machine, Node start, Node end, TimeSpan timeout, Func<T, bool> accept) {
        if (FinishWithin is { } duration) machine.Limit(start, duration);
        machine.Bind(Bind, start, end, ActionTimeout(timeout), accept, this);
    }

    /// <summary>
    /// Only accepted values advance the pattern. Supply <paramref name="otherwise"/> when the
    /// game can explain a rejected input. Return null for unrelated gameplay.
    /// </summary>
    internal Pattern<T> Where(Func<T, bool> guard, Func<T, Feedback?>? otherwise = null) => this with {
        Bind = (machine, start, end, timeout, accept) =>
            Bind(machine, start, end, timeout, value => {
                if (guard(value)) return accept(value);
                if (otherwise != null) machine.Rejected(end, value, otherwise);
                return false;
            })
    };

    internal Pattern<TResult> Select<TResult>(Func<T, TResult> capture) =>
        new(Length, (machine, start, end, timeout, accept) => {
            if (start is ActionGroup && this is not IPattern<GameAction>)
                throw new InvalidOperationException("Only player actions can form a group.");

            Connect(machine, start, end, timeout, value => accept(capture(value)));
        }) { Prompts = Prompts };

    /// <summary>
    /// Let the same action finish one attempt and start the next. The opener survives
    /// a rejected pair or a timeout waiting for the rest of the final group.
    /// </summary>
    internal Pattern<T> RepeatFrom<TAction>(Move<TAction> action) where TAction : GameEvent => this with {
        Bind = (machine, start, end, timeout, accept) => {
            Bind(machine, start, end, timeout, accept);
            machine.RepeatFrom(start, end, action.Events);
        }
    };

    /// <summary>
    /// Each from clause appends one fixed path. Only guards and captures see live values.
    /// </summary>
    internal Pattern<TResult> SelectMany<TNext, TResult>(
        Func<Unit, Pattern<TNext>> next, Func<T, TNext, TResult> capture) {
        var right = next(Unit.Default);
        return new(Length + right.Length, (machine, start, end, timeout, accept) => {
            var middle = new Node(right.Length + end.Remaining, right.ActionTimeout(timeout)) { Limit = start.Limit };
            T first = default!;
            machine.Cleared += () => first = default!;

            Connect(machine, start, middle, timeout, value => {
                first = value;
                return true;
            });
            right.Connect(machine, middle, end, timeout, second => {
                var match = capture(first, second);
                first = default!;
                return accept(match);
            });
        }) { Prompts = Prompts.Concat(right.Prompts.Select(prompt => prompt.After(Length))) };
    }

    /// <summary>
    /// Build once per independent recognizer. All observers of this stream share its progress.
    /// </summary>
    internal Observable<Progress<T>> Compile(bool feedback = true) =>
        new StateMachine(Length, feedback).Compile(this);

    IDisposable IPattern.Subscribe(StateMachine machine, IProgressListener listener) =>
        listener.Listen(machine.Compile(this));
}

internal static class Pattern {
    internal static readonly TimeSpan DefaultActionTimeout = TimeSpan.FromMilliseconds(1200);

    // Keep the precise capture type when possible. Mixed actions can still form a chord.
    extension<T>(Pattern<T>) {
        public static Pattern<T> operator |(Pattern<T> first, Pattern<T> second) => Choice(first, second);
    }

    extension(IPattern<GameAction>) {
        public static Pattern<GameAction> operator |(IPattern<GameAction> first, IPattern<GameAction> second) =>
            Choice(first, second);
    }

    extension(IPattern<GameEvent>) {
        public static Pattern<GameEvent> operator |(IPattern<GameEvent> first, IPattern<GameEvent> second) =>
            Choice(first, second);
    }

    private static Pattern<T> Choice<T>(IPattern<T> first, IPattern<T> second) =>
        new(first.Length == second.Length ? first.Length : null, (machine, start, end, timeout, accept) => {
            // Before the first event both alternatives share the same wait.
            var limit = start.Limit;
            first.Connect(machine, start, end, timeout, accept);
            if (start.Limit != limit)
                throw new InvalidOperationException("Apply FinishWithin to the whole choice.");
            second.Connect(machine, start, end, timeout, accept);
        }) { Prompts = first.Prompts };

    extension<T>(IPattern<T> action) {
        internal Connect<T> SingleAction => action.Length == 1
            ? action.Connect
            : throw new InvalidOperationException("Expected a single action.");
    }

    extension<T>(IPattern<T> expected) where T : GameEvent {
        /// <summary>
        /// Capture the expected event. A boundary that arrives first triggers any missing-input feedback.
        /// </summary>
        internal Pattern<T> Before(IPattern<GameEvent> boundary, params IPattern<GameEvent>[] others) =>
            WaitFor(expected, boundary, others, silent: false);

        /// <summary>
        /// Stop waiting without a missed-input result when another action supersedes the attempt.
        /// </summary>
        internal Pattern<T> Until(IPattern<GameEvent> boundary, params IPattern<GameEvent>[] others) =>
            WaitFor(expected, boundary, others, silent: true);
    }

    private static Pattern<T> WaitFor<T>(IPattern<T> expected, IPattern<GameEvent> boundary,
        IPattern<GameEvent>[] others, bool silent) =>
        new(1, (machine, start, end, timeout, accept) => {
            expected.SingleAction(machine, start, end, timeout, accept);
            machine.CancelOn(start, boundary.SingleAction, timeout, silent);
            foreach (var other in others)
                machine.CancelOn(start, other.SingleAction, timeout, silent);
        }) { Prompts = expected.Prompts };

    /// <summary>
    /// Match each action once on successive ticks. The result preserves actual callback order.
    /// </summary>
    internal static Pattern<IReadOnlyList<GameAction>> AnyOrder(params ReadOnlySpan<IPattern<GameAction>> actions) =>
        AnyOrder(actions, []);

    /// <summary>
    /// The actions in <paramref name="until"/> supersede the entire group, including filled slots.
    /// </summary>
    internal static Pattern<IReadOnlyList<GameAction>> AnyOrder(ReadOnlySpan<IPattern<GameAction>> actions,
        IPattern<GameEvent>[] until) {
        if (actions.Length < 2)
            throw new ArgumentException("A group needs at least two actions.", nameof(actions));

        var members = actions.ToArray();
        return new(members.Length, (machine, start, end, timeout, accept) => {
            var group = new ActionGroup(end, members.Length, sameTick: false, timeout);
            var order = new GameAction[members.Length];

            bool Capture(GameAction action) {
                order[group.Count - 1] = action;
                if (!group.IsComplete) return true;

                // Only completed matches take ownership of the array.
                var match = order;
                order = new GameAction[members.Length];
                return accept(match);
            }

            foreach (var boundary in until)
                machine.CancelOn(group, boundary.SingleAction, timeout, silent: true);
            foreach (var member in members) group.Bind(machine, member, Capture);
            group.Attach(machine, start);
            machine.Cleared += () => Array.Clear(order, 0, order.Length);
        }) { Prompts = members.SelectMany(member => member.Prompts).Select(p => p with { Position = members.Length }) };
    }

    extension<TLeft, TRight>(Pattern<TLeft>) {
        /// <summary>
        /// All inputs must share a tick. Captures stay in declaration order even if callbacks are reversed.
        /// </summary>
        public static Pattern<(TLeft Left, TRight Right)> operator +(Pattern<TLeft> left, Pattern<TRight> right) {
            int size = ChordSize(left) + ChordSize(right);
            return new ActionGroup.Chord<(TLeft, TRight)>(size, (machine, group, accept) => {
                (TLeft Left, TRight Right) pair = default;
                bool waitingForOther = false;

                bool Arrived() {
                    if (waitingForOther) return accept(pair);
                    waitingForOther = true;
                    return true;
                }

                group.Bind(machine, left, value => {
                    pair.Left = value;
                    return Arrived();
                });
                group.Bind(machine, right, value => {
                    pair.Right = value;
                    return Arrived();
                });
                machine.Cleared += () => {
                    pair = default;
                    waitingForOther = false;
                };
            }) {
                Prompts = left.Prompts.Concat(right.Prompts.Select(p => p with { Together = true }))
                    .Select(p => p with { Position = size })
            };
        }
    }

    private static int ChordSize<T>(Pattern<T> pattern) => pattern switch {
        ActionGroup.Chord<T> { Length: int size } => size,
        IPattern<GameAction> { Length: 1 } => 1,
        _ => throw new ArgumentException("Only player actions can form a chord.", nameof(pattern))
    };
}
