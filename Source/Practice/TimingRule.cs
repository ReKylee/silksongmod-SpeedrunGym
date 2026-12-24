using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;

namespace SpeedrunGym.Practice;

internal sealed class TimingRule {
    private readonly Dictionary<Metric, string> targets = [];
    private (Metric Metric, string Early, string Late)? landing;
    internal bool HasTargets => targets.Count > 0 || landing != null;
    internal IEnumerable<Metric> Targets => targets.Keys;
    internal float? InputMs { get; set; }
    internal float? LandingMs { get; set; }

    internal void Require(Metric metric, string correction) {
        InputMs ??= 60;
        if (!targets.TryAdd(metric, correction) && targets[metric] != correction)
            throw new InvalidOperationException($"Conflicting corrections for {metric.Label}.");
    }

    internal void Landing(Metric metric, float marginMs, string early, string late) {
        landing = (metric, early, late);
        LandingMs = marginMs;
    }

    internal (string Message, string Compact) Correction(in Measurement error) {
        if (landing is { } target && target.Metric == error.Metric) {
            string message = error.Value < 0 ? target.Early : target.Late;
            return (message, message);
        }
        return (targets[error.Metric], error.Metric.Label + " late");
    }

    internal (float? Minimum, float? Margin) Bounds(Metric metric) {
        if (metric == landing?.Metric) return (-LandingMs, LandingMs);
        return targets.ContainsKey(metric) ? (0, InputMs) : default;
    }

    internal bool Within(in Measurement sample) {
        var (minimum, margin) = Bounds(sample.Metric);
        return margin is { } allowed && (minimum < 0 || sample.Value >= 0)
            && Interval.WithinMargin(sample.Value, allowed);
    }

    internal (double Error, Measurement? Outside)? Evaluate(in Measurements values) {
        if (!HasTargets) return null;
        double largest = 0;
        Measurement? outside = null;
        bool missingInput = false;
        foreach (var metric in targets.Keys) {
            if (values.Find(metric) is not { } sample) {
                missingInput = true;
                continue;
            }
            double error = Math.Abs(sample.Value);
            if (!Within(sample) && (outside == null || error > largest)) outside = sample;
            largest = Math.Max(largest, error);
        }
        if (landing is { } target) {
            if (values.Find(target.Metric) is not { } alignment) return null;
            largest = Math.Max(largest, Math.Abs(alignment.Value));
            if (!Within(alignment)) return (largest, alignment);
        }
        return missingInput ? null : (largest, outside);
    }
}
