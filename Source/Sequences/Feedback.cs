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

    internal virtual string? Message => null;

    /// <summary>
    /// The result card and chart use the same reading. A missing sample leaves a gap in the chart.
    /// </summary>
    internal abstract record Measurement(string Name) : Feedback {
        internal abstract double? Sample { get; }
        internal virtual string Unit => "";
        internal abstract string? Detail(bool timing, bool frames);
    }

    /// <summary>
    /// A time shown on the result card. Supply <paramref name="LateAdvice"/> to grade it
    /// against the margin. A value exactly on the boundary passes.
    /// </summary>
    internal sealed record Duration(string Name, TimeSpan Value, string? LateAdvice = null) : Measurement(Name) {
        internal Duration(string name, GameEvent from, GameEvent to)
            : this(name, to.ElapsedSince(from)) => Frames = to.Frame - from.Frame;

        internal int? Frames { get; init; }
        internal TimeSpan? Target { get; init; }
        internal bool Landing { get; init; }
        internal string? Problem { get; init; }

        internal override double? Sample => Value.TotalMilliseconds;
        internal override string Unit => " ms";

        internal override string? Detail(bool timing, bool frames) {
            string? count = frames && Frames is { } n ? $"{n} {(n is 1 or -1 ? "frame" : "frames")}" : null;
            if (!timing) return count == null ? null : $"{Name}  {count}";
            var time = FormatTime();
            return count == null ? $"{Name}  {time}" : $"{Name}  {time} ({count})";
        }

        private string FormatTime() {
            double ms = Value.TotalMilliseconds;
            return ms switch {
                0 when Target.HasValue && !Landing => "0 ms  First opportunity",
                // Rounding 60.4 ms to 60 ms would hide a miss against a 60 ms target.
                _ when Target is { } target && Math.Abs(Math.Abs(ms) - target.TotalMilliseconds) < .5 =>
                    $"{ms:+0.####;-0.####;0}{Unit}",
                > 0 and < .5 => "<1 ms",
                < 0 and > -.5 => "<1 ms early",
                _ when Landing || Target.HasValue => $"{ms:+0;-0;0}{Unit}",
                _ => $"{ms:0}{Unit}"
            };
        }
    }

    /// <summary>
    /// Only grade the time the player could have acted. If the game never reported readiness,
    /// show the full interval under its own name.
    /// </summary>
    internal static Duration Delay(GameEvent from, GameEvent to, string name, string advice, string interval) =>
        to is InputEvent action && action.DelayAfter(from) is { } delay
            ? new Duration(name, delay, advice) { Frames = action.DelayFramesAfter(from) }
            : new Duration(interval, from, to);

    internal sealed record ButtonState(string Name, bool Held) : Measurement(Name) {
        internal override double? Sample => Held ? 1 : 0;
        internal override string Detail(bool timing, bool frames) => $"{Name}  {(Held ? "Held" : "Neutral")}";
    }

    internal sealed record Height(string Name, float Value) : Measurement(Name) {
        internal override double? Sample => float.IsFinite(Value) ? Value : null;
        internal override string Unit => " units";
        internal override string? Detail(bool timing, bool frames) =>
            Sample.HasValue ? $"{Name}  {Value:0.###}{Unit}" : null;
    }

    internal sealed record Damage(string Name, int Value) : Measurement(Name) {
        internal override double? Sample => Value;
        internal override string Detail(bool timing, bool frames) => $"{Name}  {Value}";
    }

    internal sealed record Observation(string Description) : Feedback {
        internal override string Message => Description;
    }

    internal sealed record Blocked(string Reason) : Feedback {
        internal override string Message => Reason;
    }

    internal sealed record Correction(string Problem, string Advice) : Feedback {
        internal override string Message => $"{Problem} {Advice}";
    }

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
