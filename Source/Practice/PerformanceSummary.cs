using System;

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
    internal static readonly Metric[] AllMetrics = (Metric[])Enum.GetValues(typeof(Metric));
    private readonly MetricStats[] series = Array.ConvertAll(AllMetrics, _ => new MetricStats());
    private readonly int[] totals = new int[Enum.GetValues(typeof(Verdict)).Length];
    private readonly double[] scratch = new double[AttemptHistory.Capacity];
    internal MetricStats this[Metric metric] => series[(int)metric];
    internal int this[Verdict grade] => totals[(int)grade];
    internal MetricStats Timing { get; } = new();
    internal int Count { get; private set; }
    internal double TimeScale { get; private set; }

    internal void Update(AttemptHistory history, int limit, TimingRule timing, bool showCharts) {
        Count = Math.Min(history.Count, limit);
        int offset = history.Count - Count;
        Array.Clear(totals, 0, totals.Length);
        Timing.Clear(null);
        if (showCharts) {
            foreach (var metric in AllMetrics) this[metric].Clear(timing.MarginFor(metric), timing.MinimumFor(metric));
        }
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
        foreach (var key in AllMetrics) {
            var data = this[key];
            if (data.Count == 0) continue;
            data.Compute(scratch);
            if (!Metrics.Timed(key)) continue;
            range = Math.Max(range, Math.Max(data.MarginMs ?? 0, Math.Max(Math.Abs(data.Min), Math.Abs(data.Max))));
        }
        TimeScale = Math.Ceiling(range / 25) * 25;
    }

    private void Add(int index, in Result result, in TimingRule timing) {
        for (int i = 0; i < Measurements.Capacity; ++i) {
            if (result.Measurements[i] is not { } sample) continue;
            this[sample.Metric].Include(index, sample.Value, timing.Within(sample));
        }
    }
}
