using System;
using System.Linq;
using SpeedrunGym.Attempts;

namespace SpeedrunGym.Practice;

// A chain supplies its clocks. Other measurements are named directly by the technique.
internal readonly struct TimingRule(float inputMs, Metric[] inputs, float? landingMs = null, string? dashCue = null) {
    internal TimingRule(float inputMs, string? dashCue = null) : this(inputMs, [], null, dashCue) { }

    internal TimingRule Resolve(Step[] steps) {
        if (inputs is not { Length: 0 }) return this;
        var clocks = steps.Where(step => step.Clock.HasValue).Select(step => step.Clock!.Value).ToArray();
        if (clocks.Length == 0) throw new InvalidOperationException("A timed sequence needs a clock.");
        return new TimingRule(inputMs, clocks, LandingMs, dashCue);
    }

    internal float? InputMs => inputs == null ? null : inputMs;
    internal float? LandingMs { get; } = landingMs;

    internal TimingRule WithMargins(float? input, float? landing) =>
        inputs == null ? default : new(input ?? inputMs, inputs, LandingMs.HasValue ? landing ?? LandingMs : null, dashCue);

    internal float? MarginFor(Metric metric) {
        if (metric == Metric.HeightAlignment) return LandingMs;
        return inputs != null && Array.IndexOf(inputs, metric) >= 0 ? inputMs : null;
    }

    internal string Correction(in Measure error) => error.Metric switch {
        Metric.HeightAlignment => error.Value < 0 ? "Start the pogo higher." : "Start the pogo lower.",
        Metric.Direction => "Move sooner after landing.",
        Metric.Jump => "Buffer Jump just before landing.",
        Metric.WallCling => "Press Jump sooner after clinging.",
        Metric.WallJump => "Queue Jump sooner.",
        Metric.Pogo => "Press Down and Attack sooner.",
        Metric.Dash => dashCue ?? "Dash sooner.",
        Metric.MiddleSlash => "Slash sooner after the first dash.",
        Metric.FinalSlash => "Slash sooner after the air dash.",
        Metric.CastDelay => "Cast sooner.",
        Metric.Repress => "Repress Jump sooner.",
        _ => "Attack sooner after the dash."
    };

    internal float? MinimumFor(Metric metric) => metric == Metric.HeightAlignment ? -LandingMs :
        MarginFor(metric).HasValue ? 0 : null;

    internal bool Within(in Measure sample) =>
        MarginFor(sample.Metric) is { } margin && Within(sample, margin);

    private static bool Within(in Measure sample, float margin) =>
        (sample.Metric == Metric.HeightAlignment || sample.Value >= 0)
        && Interval.WithinMargin(sample.Value, margin);

    internal (double Error, Measure? Outside)? Evaluate(in Measurements values) {
        if (inputs == null) return null;
        double largest = 0;
        Measure? outside = null;
        foreach (var metric in inputs) {
            if (values.Find(metric) is not { } sample) return null;
            double error = Math.Abs(sample.Value);
            if (!Within(sample, inputMs) && (outside == null || error > largest))
                outside = sample;
            largest = Math.Max(largest, error);
        }

        // Correct the landing before asking the player to change the follow-up.
        if (LandingMs is { } margin) {
            if (values.Find(Metric.HeightAlignment) is not { } landing) return null;
            if (!Within(landing, margin)) outside = landing;
            largest = Math.Max(largest, Math.Abs(landing.Value));
        }
        return (largest, outside);
    }
}
