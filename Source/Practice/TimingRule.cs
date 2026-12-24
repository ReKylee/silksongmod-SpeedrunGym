using System;
using SpeedrunGym.Attempts;

namespace SpeedrunGym.Practice;

// The catalog owns the required inputs. Each session can change their margins.
internal readonly struct TimingRule(float inputMs, Metric[] inputs, float? landingMs = null) {
    internal float? InputMs => inputs == null ? null : inputMs;
    internal float? LandingMs { get; } = landingMs;

    internal TimingRule WithMargins(float? input, float? landing) =>
        inputs == null ? default : new(input ?? inputMs, inputs, LandingMs.HasValue ? landing ?? LandingMs : null);

    internal float? MarginFor(Metric metric) {
        if (metric == Metric.HeightAlignment) return LandingMs;
        return inputs != null && Array.IndexOf(inputs, metric) >= 0 ? inputMs : null;
    }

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
