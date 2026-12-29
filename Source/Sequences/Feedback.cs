using System;
using System.Collections.Generic;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

internal enum Outcome {
    Success,
    Almost,
    Missed,
    Observed
}

/// <summary>
/// A measurement or observation adds context. A correction identifies a mistake.
/// A blocked result explains why the game prevented a verdict on the goal.
/// </summary>
internal abstract record Feedback {
    private Feedback() { }

    /// <summary>
    /// A time shown on the result card. Supply <paramref name="LateAdvice"/> to grade it
    /// against the margin. A value exactly on the boundary passes.
    /// </summary>
    internal sealed record Duration(string Name, TimeSpan Value, string? LateAdvice = null) : Feedback {
        internal Duration(string name, GameEvent from, GameEvent to)
            : this(name, to.ElapsedSince(from)) => Frames = to.Frame - from.Frame;

        internal int? Frames { get; init; }
        internal TimeSpan? Target { get; init; }
        internal bool Landing { get; init; }
        internal string? Problem { get; init; }
    }

    /// <summary>
    /// Only grade the time the player could have acted. If the game never reported readiness,
    /// show the full interval under its own name.
    /// </summary>
    internal static Duration Delay(GameEvent from, GameEvent to, string name, string advice, string interval) =>
        to is InputEvent action && action.DelayAfter(from) is { } delay
            ? new Duration(name, delay, advice) { Frames = action.DelayFramesAfter(from) }
            : new Duration(interval, from, to);

    internal sealed record ButtonState(string Name, bool Held) : Feedback;
    internal sealed record Height(string Name, float Value) : Feedback;
    internal sealed record Damage(string Name, int Value) : Feedback;
    internal sealed record Observation(string Description) : Feedback;
    internal sealed record Blocked(string Reason) : Feedback;
    internal sealed record Correction(string Problem, string Advice) : Feedback;

    internal static Outcome Grade(IReadOnlyList<Feedback> report, Feedback? interruption = null) {
        if (interruption is Blocked) return Outcome.Observed;
        if (interruption != null) return Outcome.Missed;
        var outcome = Outcome.Success;
        for (int i = 0; i < report.Count; i++) {
            if (report[i] is Correction) return Outcome.Almost;
            if (report[i] is Blocked) outcome = Outcome.Observed;
        }
        return outcome;
    }

    // Elapsed intervals (animation time, queue wait, etc.) are informative, never graded.
    internal static void Append(List<Feedback> report, IReadOnlyList<Feedback> items,
        TimeSpan margin, TimeSpan? landingMargin = null) {
        int start = report.Count;
        report.AddRange(items);
        for (int i = 0; i < items.Count; i++) {
            if (items[i] is not Duration { LateAdvice: { } advice } delay) continue;
            var target = delay.Landing ? landingMargin ?? delay.Target ?? margin : margin;
            report[start + i] = delay with { Target = target, LateAdvice = null, Problem = null };
            if (delay.Value.Duration() <= target) continue;
            var problem = delay.Problem ?? $"{delay.Name} exceeded the {target.TotalMilliseconds:0.####} ms target.";
            report.Add(new Correction(problem, advice));
        }
    }
}
