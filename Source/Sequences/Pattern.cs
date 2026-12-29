using System;
using System.Collections.Generic;
using System.Linq;
using R3;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

internal enum ActionOrder { Sequential, Together, Any }

internal interface IPattern {
    int? Length { get; }
    IEnumerable<Prompt> Prompts { get; }
    IDisposable Subscribe(StateMachine machine, IProgressListener listener);
}

internal interface IPattern<out T> : IPattern {
    void Connect(Binding path, Func<T, Decision> accept);
}

/// <summary>
/// Describes transitions and their typed result. Each occurrence binds its own
/// captures when the query is compiled, even when a child pattern is reused.
/// </summary>
internal record Pattern<T> : IPattern<T> {
    private Action<Binding, Func<T, Decision>> Wire { get; init; }

    internal ActionOrder Order { get; }

    internal Pattern(int? length, Action<Binding, Func<T, Decision>> wire, ActionOrder order = ActionOrder.Sequential) {
        Order = order;
        Length = length;
        Wire = wire;
    }

    /// <summary>
    /// Number of actions in a match, or <see langword="null"/> when alternatives have different lengths.
    /// </summary>
    public int? Length { get; }
    public IEnumerable<Prompt> Prompts {
        get;
        init => field = Prompt.Confirm(value, Length);
    } = [];

    /// <summary>
    /// Evaluates this pattern's result when tracking is enabled. Replacing this
    /// function on a copy leaves feedback from nested patterns intact.
    /// </summary>
    internal Func<T, IReadOnlyList<Feedback>>? Feedback { get; init; }

    /// <summary>
    /// Ends the wait for this action or group, for example when Hornet lands
    /// before an air dash. Use <see cref="Missing"/> to explain the interruption.
    /// </summary>
    internal IPattern<GameEvent>? ExpiresOn { get; init; }

    /// <summary>
    /// Explains a timeout or an early end to this wait. Leave unset when an
    /// incomplete sequence is too ambiguous to count as an attempt.
    /// </summary>
    internal Feedback.Correction? Missing { get; init; }

    /// <summary>
    /// Timing tolerance for grading. It does not shorten the wait for the next action.
    /// The player's setting takes precedence on the outermost pattern.
    /// </summary>
    internal TimeSpan? Margin {
        get;
        init => field = value < TimeSpan.Zero ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    /// <summary>
    /// Maximum time between consecutive actions.
    /// </summary>
    internal TimeSpan? Timeout {
        get;
        init {
            if (value <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value));
            if (value != null && Length == 1) throw new InvalidOperationException("A timeout requires at least two actions.");
            field = value;
        }
    }

    /// <summary>
    /// One deadline for this whole follow-up, measured from the preceding action.
    /// </summary>
    internal TimeSpan? FinishWithin {
        get;
        init => field = value <= TimeSpan.Zero ? throw new ArgumentOutOfRangeException(nameof(value)) : value;
    }

    private TimeSpan WaitTime(TimeSpan inherited) => Timeout ?? FinishWithin ?? inherited;

    public void Connect(Binding path, Func<T, Decision> accept) {
        var scope = path with {
            Timeout = WaitTime(path.Timeout),
            Margin = path.Whole && path.Machine.InputMargin is { } setting ? setting : Margin ?? path.Margin
        };
        if (!scope.AtStart && FinishWithin is { } limit) scope.From.BeginWindow(limit, scope.Timeout);
        if (scope.Graded && !scope.AtStart && Missing != null) scope.From.Expect(Missing);
        if (Order != ActionOrder.Sequential && scope.From is not GroupState)
            scope = scope.EnterGroup(Length!.Value, Order == ActionOrder.Together, Missing);
        if (ExpiresOn is { } boundary) {
            if (Length != 1 && Order == ActionOrder.Sequential)
                throw new InvalidOperationException("Set ExpiresOn on the action or group whose window closes.");
            if (boundary.Length != 1) throw new InvalidOperationException("A deadline requires a single event.");
            if (!scope.AtStart) boundary.Connect(scope with { To = path.Machine.Start }, static _ => Decision.Advance);
        }

        if (!scope.Graded || Feedback is not { } describe) {
            Wire(scope, accept);
            return;
        }

        var machine = scope.Machine;
        var margin = scope.Margin;
        Wire(scope, value => {
            machine.Record(describe(value), margin);
            return accept(value);
        });
    }

    /// <summary>
    /// A rejected action ends the attempt. For an <see cref="ExpiresOn"/> event
    /// the guard decides whether the wait expires. Use <see cref="Feedback"/>
    /// for mistakes that still allow completion.
    /// </summary>
    internal Pattern<T> Where(Func<T, bool> guard, Func<T, Feedback?>? otherwise = null) => this with {
        Wire = (path, accept) => {
            var explain = path.Graded ? otherwise : null;
            Wire(path, value => guard(value) ? accept(value) : Decision.Reject(explain?.Invoke(value)));
        }
    };

    /// <summary>
    /// Narrow a choice to the event that can advance it. The original event
    /// remains available to <paramref name="otherwise"/> on a rejected attempt.
    /// </summary>
    internal Pattern<TEvent> OfType<TEvent>(Func<TEvent, bool>? guard = null, Func<T, Feedback?>? otherwise = null)
        where TEvent : T =>
        new(Length, (path, accept) => {
            var explain = path.Graded ? otherwise : null;
            Connect(path, value => value is TEvent action && (guard == null || guard(action))
                ? accept(action)
                : Decision.Reject(explain?.Invoke(value)));
        }) { Prompts = Prompts };

    /// <summary>
    /// Chooses the value passed to an enclosing pattern. Feedback from the matched
    /// actions survives even when <paramref name="project"/> omits them.
    /// </summary>
    internal Pattern<TResult> Select<TResult>(Func<T, TResult> project) =>
        new(Length, (path, accept) => {
            if (path.From is GroupState && this is not IPattern<GameAction>)
                throw new InvalidOperationException("Only player actions can form a group.");
            Connect(path, value => accept(project(value)));
        }) { Prompts = Prompts };

    /// <summary>
    /// Each <c>from</c> waits for the next action in confirmation order. The game can
    /// confirm several actions in one update. Raw button changes in one sample have no order.
    /// </summary>
    /// <remarks>
    /// The query calls <paramref name="next"/> once during construction.
    /// <paramref name="project"/> receives both captured values during play.
    /// </remarks>
    internal Pattern<TResult> SelectMany<TNext, TResult>(
        Func<Unit, Pattern<TNext>> next, Func<T, TNext, TResult> project) {
        var right = next(Unit.Default);
        return new(Length + right.Length, (path, accept) => {
            var join = path.Wait(right.Length, right.WaitTime(path.Timeout));
            T first = default!;
            path.Machine.Cleared += () => first = default!;
            Connect(path with { To = join }, value => {
                first = value;
                return Decision.Advance;
            });
            right.Connect(path with { From = join }, second => accept(project(first, second)));
        }) { Prompts = Prompts.Concat(right.Prompts.Select(p => p.After(Length))) };
    }

    private Observable<Progress<T>> Compile(StateMachine machine) {
        var path = new Binding(machine, machine.Start, machine.End,
            Pattern.DefaultTimeout, TimeSpan.FromMilliseconds(Pattern.DefaultMarginMs), []);
        T result = default!;
        machine.Cleared += () => result = default!;
        Connect(path, value => {
            result = value;
            return Decision.Advance;
        });
        machine.Start.LinkOpenings(path.Waits, machine.End);
        return machine.Run(() => result);
    }

    internal Observable<Progress<T>> Compile(DeadlineQueue deadlines, bool feedback = true) =>
        Compile(new StateMachine(deadlines, Length, feedback));

    IDisposable IPattern.Subscribe(StateMachine machine, IProgressListener listener) =>
        listener.Listen(Compile(machine));
}

internal static class Pattern {
    internal const float DefaultMarginMs = 60f;
    internal static readonly TimeSpan DefaultTimeout = TimeSpan.FromMilliseconds(500);

    extension<T>(Pattern<T>) {
        public static Pattern<T> operator |(Pattern<T> left, Pattern<T> right) => Choice(left, right);
    }

    extension(IPattern<GameAction>) {
        public static Pattern<GameAction> operator |(IPattern<GameAction> left, IPattern<GameAction> right) => Choice(left, right);
    }

    extension(IPattern<GameEvent>) {
        public static Pattern<GameEvent> operator |(IPattern<GameEvent> left, IPattern<GameEvent> right) => Choice(left, right);
    }

    /// <summary>
    /// The alternatives in <c>left | right</c> must start on distinct event streams.
    /// The first matching stream selects its branch, even if a guard then rejects it.
    /// The journal uses the left branch's prompts unless the author supplies others.
    /// </summary>
    private static Pattern<T> Choice<T>(IPattern<T> left, IPattern<T> right) =>
        new(left.Length == right.Length ? left.Length : null, (path, accept) => {
            var limit = path.From.Limit;
            left.Connect(path, accept);
            if (path.From.Limit != limit) throw new InvalidOperationException("Apply FinishWithin to the whole choice.");
            right.Connect(path, accept);
        }) { Prompts = left.Prompts };

    /// <summary>
    /// Accept each member once, on the same or different ticks. Captures follow arrival order.
    /// </summary>
    internal static Pattern<IReadOnlyList<GameAction>> AnyOrder(params ReadOnlySpan<IPattern<GameAction>> actions) {
        if (actions.Length < 2)
            throw new ArgumentException("Expected at least two individual actions.", nameof(actions));
        return GroupPatterns.AnyOrder(actions.ToArray());
    }

    extension<TLeft, TRight>(Pattern<TLeft>) {
        /// <summary>
        /// All actions in a chord share a tick. The result follows declaration order.
        /// </summary>
        public static Pattern<(TLeft Left, TRight Right)> operator +(Pattern<TLeft> left, Pattern<TRight> right) =>
            GroupPatterns.Together(left, right);
    }
}
