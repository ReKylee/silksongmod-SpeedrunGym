using System;
using System.Collections.Generic;
using SpeedrunGym.Game;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;

namespace SpeedrunGym.Practice;

/// <summary>
/// One chart for a named measurement. The slot follows the attempt, so missing samples leave gaps.
/// </summary>
internal sealed class MetricStats(string name, Feedback measurement) {
    internal readonly record struct Sample(int Slot, double Value, bool Graded, bool Within = false);

    internal string Name { get; } = name;
    internal Feedback Measurement { get; private set; } = measurement;
    internal double? MarginMs { get; private set; }
    internal List<Sample> Samples { get; } = [];
    internal int Count => Samples.Count;
    internal int GradedCount { get; private set; }
    internal int InMargin { get; private set; }
    internal int ZeroCount { get; private set; }
    internal double Min { get; private set; }
    internal double Max { get; private set; }
    internal double Median { get; private set; }

    internal void Add(int slot, Feedback item, double value) {
        // Only samples with a target contribute to the margin count.
        bool graded = item is Duration { Target: not null };
        if (graded) {
            if (GradedCount == 0) Measurement = item;
            GradedCount++;
        }
        Samples.Add(new Sample(slot, value, graded));
        if (value == 0) ZeroCount++;
    }

    internal void SetMargin(double marginMs) {
        if (marginMs == MarginMs) return;
        MarginMs = marginMs;
        InMargin = 0;
        for (int i = 0; i < Samples.Count; i++) {
            var sample = Samples[i];
            if (!sample.Graded) continue;
            bool within = Math.Abs(sample.Value) <= marginMs;
            if (within) InMargin++;
            if (sample.Within != within) Samples[i] = sample with { Within = within };
        }
    }

    internal void Compute(List<double> values) {
        values.Clear();
        foreach (var point in Samples) values.Add(point.Value);
        Median = SortAndFindMedian(values);
        Min = values[0];
        Max = values[^1];
    }

    internal static double SortAndFindMedian(List<double> samples) {
        samples.Sort();
        return (samples[samples.Count / 2] + samples[(samples.Count - 1) / 2]) * .5;
    }
}

/// <summary>
/// Counts recorded grades separately from the player's current timing targets.
/// Each completed attempt contributes its largest timing error to the median.
/// </summary>
internal sealed class PerformanceSummary {
    private const int PracticeLimit = 20;
    private const int ChartLimit = 40;
    private readonly Dictionary<string, MetricStats> metrics = new(StringComparer.Ordinal);
    private readonly int[] totals = new int[Enum.GetValues(typeof(Outcome)).Length];
    private readonly List<double> values = new(ChartLimit);

    internal Dictionary<string, MetricStats>.ValueCollection Charts => metrics.Values;
    internal int this[Outcome grade] => totals[(int)grade];
    internal int Count { get; private set; }
    internal double TimeScale { get; private set; }
    internal bool SignedTime { get; private set; }
    internal int TimedAttempts { get; private set; }
    internal int WithinMargin { get; private set; }
    internal double MedianErrorMs { get; private set; }

    /// <summary>
    /// The practice tab only needs recent attempts. Performance also counts the original
    /// grades across the whole history and builds the chart samples.
    /// </summary>
    internal void Update(AttemptHistory history, bool detail, float? inputMs, float? landingMs) {
        Count = Math.Min(history.Count, detail ? ChartLimit : PracticeLimit);
        Array.Clear(totals, 0, totals.Length);
        metrics.Clear();
        values.Clear();

        int offset = history.Count - Count;
        for (int i = detail ? 0 : offset; i < history.Count; i++) {
            var result = history[i];
            totals[(int)result.Outcome]++;
            if (i >= offset) Include(i - offset, result, detail);
        }

        TimedAttempts = values.Count;
        MedianErrorMs = TimedAttempts > 0 ? MetricStats.SortAndFindMedian(values) : 0;
        foreach (var chart in Charts) chart.Compute(values);
        UpdateMargins(history, inputMs, landingMs);
    }

    /// <summary>
    /// A margin edit changes which points are in the band. It leaves the measurements,
    /// medians and recorded grades intact.
    /// </summary>
    internal void UpdateMargins(AttemptHistory history, float? inputMs, float? landingMs) {
        var input = GameTime.Margin(inputMs);
        var landing = GameTime.Margin(landingMs);
        double Limit(Duration duration, TimeSpan target) =>
            ((duration.Landing ? landing : input) ?? target).TotalMilliseconds;

        // A single late input puts the whole attempt outside the margin.
        WithinMargin = TimedAttempts;
        for (int i = history.Count - Count; i < history.Count; i++) {
            var result = history[i];
            if (result.Outcome == Outcome.Missed) continue;
            var report = result.Feedback;
            for (int j = 0; j < report.Count; j++) {
                if (report[j] is not Duration { Target: { } target } delay) continue;
                if (Math.Abs(delay.Value.TotalMilliseconds) <= Limit(delay, target)) continue;
                WithinMargin--;
                break;
            }
        }

        // Use one time scale so a glance down the same column compares the inputs of one combo.
        double extent = 50;
        SignedTime = false;
        foreach (var chart in Charts) {
            if (chart.Measurement is not Duration duration) continue;
            SignedTime |= duration.Landing || chart.Min < 0;
            if (duration.Target is { } target) chart.SetMargin(Limit(duration, target));
            extent = Math.Max(extent, chart.MarginMs ?? 0);
            extent = Math.Max(extent, Math.Max(Math.Abs(chart.Min), Math.Abs(chart.Max)));
        }
        TimeScale = Math.Ceiling(extent / 25) * 25;
    }

    /// <summary>
    /// Each attempt occupies one column across all charts for this technique.
    /// Reuse a measurement name across variations only if its meaning and units match.
    /// </summary>
    private void Include(int slot, Result result, bool detail) {
        // A missed follow-up can still have useful earlier measurements in the per-input charts.
        bool complete = result.Outcome != Outcome.Missed;
        if (!complete && !detail) return;
        var report = result.Feedback;
        double? maxError = null;
        for (int i = 0; i < report.Count; i++) {
            var item = report[i];
            switch (item) {
                case Duration duration:
                    double ms = duration.Value.TotalMilliseconds;
                    if (complete && duration.Target.HasValue) maxError = Math.Max(maxError ?? 0, Math.Abs(ms));
                    if (detail) Plot(duration.Name, item, ms);
                    break;
                case Height height when detail && float.IsFinite(height.Value):
                    Plot(height.Name, height, height.Value);
                    break;
                case Damage damage when detail:
                    Plot(damage.Name, damage, damage.Value);
                    break;
                case ButtonState button when detail:
                    Plot(button.Name, button, button.Held ? 1 : 0);
                    break;
            }
        }
        if (maxError.HasValue) values.Add(maxError.Value);

        void Plot(string name, Feedback measurement, double value) {
            if (!metrics.TryGetValue(name, out var chart)) {
                chart = new MetricStats(name, measurement);
                metrics.Add(name, chart);
            }
            chart.Add(slot, measurement, value);
        }
    }
}
