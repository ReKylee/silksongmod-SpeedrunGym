using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;

namespace SpeedrunGym.Practice;

internal sealed class TimingRule(float inputMs, float? landingMs) {
    private readonly Dictionary<Metric, string> targets = new();
    private float? overrideMs, overrideLanding;
    internal float? InputMs => targets.Count == 0 ? null : overrideMs ?? inputMs;
    internal float? LandingMs => overrideLanding ?? landingMs;

    internal void SetMargins(float? input, float? landing) {
        overrideMs = input;
        overrideLanding = landing;
    }

    internal void Require(Metric metric, string correction) {
        if (!targets.TryAdd(metric, correction) && targets[metric] != correction)
            throw new InvalidOperationException($"Conflicting corrections for {metric}.");
    }

    internal string Correction(in Measure error) => error.Metric == Metric.HeightAlignment
        ? error.Value < 0 ? "Start the pogo higher." : "Start the pogo lower."
        : targets[error.Metric];

    internal float? MarginFor(Metric metric) => metric == Metric.HeightAlignment ? LandingMs :
        targets.ContainsKey(metric) ? InputMs : null;

    internal float? MinimumFor(Metric metric) => metric == Metric.HeightAlignment ? -LandingMs :
        targets.ContainsKey(metric) ? 0 : null;

    internal bool Within(in Measure sample) => MarginFor(sample.Metric) is { } allowed
        && (sample.Metric == Metric.HeightAlignment || sample.Value >= 0)
        && Interval.WithinMargin(sample.Value, allowed);

    internal (double Error, Measure? Outside)? Evaluate(in Measurements values) {
        if (targets.Count == 0 && !LandingMs.HasValue) return null;
        double largest = 0;
        Measure? outside = null;
        foreach (var metric in targets.Keys) {
            if (values.Find(metric) is not { } sample) return null;
            double error = Math.Abs(sample.Value);
            if (!Within(sample) && (outside == null || error > largest)) outside = sample;
            largest = Math.Max(largest, error);
        }
        if (LandingMs.HasValue) {
            if (values.Find(Metric.HeightAlignment) is not { } landing) return null;
            if (!Within(landing)) outside = landing;
            largest = Math.Max(largest, Math.Abs(landing.Value));
        }
        return (largest, outside);
    }
}
