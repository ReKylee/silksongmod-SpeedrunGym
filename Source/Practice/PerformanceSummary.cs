using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal sealed class MetricStats {
    private readonly (double Value, int Slot, bool Within)[] values = new (double, int, bool)[AttemptHistory.Capacity];

    internal ReadOnlySpan<(double Value, int Slot, bool Within)> Samples => values.AsSpan(0, Count);
    internal int Count { get; private set; }
    internal int InMargin { get; private set; }
    internal int ZeroCount { get; private set; }
    internal float? MarginMs { get; private set; }
    internal double Min { get; private set; }
    internal double Max { get; private set; }
    internal double Median { get; private set; }

    internal void Clear(float? margin) {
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
    internal static readonly Metric[] AllMetrics = (Metric[])Enum.GetValues(typeof(Metric));
    private readonly MetricStats[] series = Array.ConvertAll(AllMetrics, _ => new MetricStats());
    private readonly int[] totals = new int[Enum.GetValues(typeof(Verdict)).Length];
    private readonly double[] scratch = new double[AttemptHistory.Capacity];
    internal MetricStats this[Metric metric] => series[(int)metric];
    internal int this[Verdict grade] => totals[(int)grade];
    internal MetricStats Timing { get; } = new();
    internal int Count { get; private set; }
    internal double TimeScale { get; private set; }

    internal void Update(AttemptHistory history, int limit, PracticeSession session, Technique technique, bool showCharts) {
        Count = Math.Min(history.Count, limit);
        int offset = history.Count - Count;
        Array.Clear(totals, 0, totals.Length);
        Timing.Clear(null);
        foreach (var metric in AllMetrics) this[metric].Clear(session.MarginFor(technique, metric));
        for (int i = showCharts ? 0 : offset; i < history.Count; i++) {
            ref readonly var result = ref history[i];
            totals[(int)result.Verdict]++;
            if (i >= offset) Add(i - offset, result.Measurements, showCharts);
        }
        if (!showCharts) {
            Timing.Compute(scratch);
            return;
        }
        double range = 50;
        foreach (var key in AllMetrics) {
            var data = this[key];
            if (data.Count == 0) continue;
            data.Compute(scratch);
            if (!Metrics.Timed(key)) continue;
            range = Math.Max(range, Math.Max(data.MarginMs ?? 0, Math.Max(Math.Abs(data.Min), Math.Abs(data.Max))));
        }
        TimeScale = Math.Ceiling(range / 25) * 25;
    }

    private void Add(int index, in Measurements values, bool detailed) {
        double largest = -1;
        bool allWithin = true;
        for (int i = 0; i < Measurements.Capacity; ++i) {
            if (values[i] is not { } sample) continue;
            var stats = this[sample.Metric];
            bool pass = stats.MarginMs is { } margin && Interval.WithinMargin(sample.Value, margin);
            if (detailed) stats.Include(index, sample.Value, pass);
            else if (stats.MarginMs.HasValue) {
                largest = Math.Max(largest, Math.Abs(sample.Value));
                allWithin &= pass;
            }
        }
        if (!detailed && largest >= 0) Timing.Include(index, largest, allWithin);
    }
}
