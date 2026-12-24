using System;
using System.Collections.Generic;

namespace SpeedrunGym.Practice;

internal sealed class MetricStats {
    private readonly (double Value, int Slot, bool Within)[] values = new (double, int, bool)[AttemptHistory.Capacity];

    internal ReadOnlySpan<(double Value, int Slot, bool Within)> Samples => values.AsSpan(0, Count);
    internal int Count { get; private set; }
    internal int InMargin { get; private set; }
    internal int ZeroCount { get; private set; }
    internal float? MinimumMs { get; private set; }
    internal float? MarginMs { get; private set; }
    internal double Min { get; private set; }
    internal double Max { get; private set; }
    internal double Median { get; private set; }

    internal void Clear(float? margin, float? minimum = null) {
        MinimumMs = minimum;
        MarginMs = margin;
        Count = InMargin = ZeroCount = 0;
        Min = Max = Median = 0;
    }

    internal void Include(int slot, double value, bool within) {
        if (within) InMargin++;
        if (value == 0) ZeroCount++;
        values[Count++] = (value, slot, within);
    }

    internal void Compute(double[] work) {
        if (Count == 0) return;
        for (int i = 0; i < Count; ++i) work[i] = values[i].Value;
        Array.Sort(work, 0, Count);
        Min = work[0];
        Max = work[Count - 1];
        Median = (work[Count / 2] + work[(Count - 1) / 2]) * .5;
    }
}

internal sealed class PerformanceSummary {
    private readonly Dictionary<Metric, MetricStats> series = [];
    private readonly List<MetricStats> charts = [];
    internal Dictionary<Metric, MetricStats>.KeyCollection Metrics => series.Keys;
    private readonly int[] totals = new int[Enum.GetValues(typeof(Verdict)).Length];
    private readonly double[] scratch = new double[AttemptHistory.Capacity];
    internal MetricStats this[Metric metric] => series[metric];
    internal int this[Verdict grade] => totals[(int)grade];
    internal MetricStats Timing { get; } = new();
    internal int Count { get; private set; }
    internal double TimeScale { get; private set; }

    internal void Update(AttemptHistory history, int limit, TimingRule timing, bool showCharts) {
        Count = Math.Min(history.Count, limit);
        int offset = history.Count - Count;
        Array.Clear(totals, 0, totals.Length);
        Timing.Clear(null);
        series.Clear();
        for (int i = showCharts ? 0 : offset; i < history.Count; i++) {
            ref readonly var result = ref history[i];
            totals[(int)result.Verdict]++;
            if (i < offset) continue;
            if (showCharts) Add(i - offset, result, timing);
            else if (timing.Evaluate(result.Measurements) is { } score)
                Timing.Include(i - offset, score.Error, score.Outside == null);
        }
        if (!showCharts) {
            Timing.Compute(scratch);
            return;
        }
        double range = 50;
        foreach (var (key, data) in series) {
            data.Compute(scratch);
            if (!key.Timed) continue;
            range = Math.Max(range, Math.Max(data.MarginMs ?? 0, Math.Max(Math.Abs(data.Min), Math.Abs(data.Max))));
        }
        TimeScale = Math.Ceiling(range / 25) * 25;
    }

    private void Add(int index, in Result result, TimingRule timing) {
        for (int i = 0; i < Measurements.Capacity; ++i) {
            if (result.Measurements[i] is not { } sample) continue;
            var metric = sample.Metric;
            if (!series.TryGetValue(metric, out var stats)) {
                if (series.Count == charts.Count) charts.Add(new MetricStats());
                stats = charts[series.Count];
                var (minimum, margin) = timing.Bounds(metric);
                stats.Clear(margin, minimum);
                series.Add(metric, stats);
            }
            stats.Include(index, sample.Value, timing.Within(sample));
        }
    }
}
