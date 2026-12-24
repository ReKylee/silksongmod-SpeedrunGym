using System;
using System.Text;
using SpeedrunGym.Attempts;

namespace SpeedrunGym.Practice;

internal enum Verdict { Good, Almost, Missed, Observed }

internal readonly struct Measure {
    internal Metric Metric { get; }
    internal double Value { get; }
    internal int? Frames { get; }

    internal Measure(Metric metric, double value, int? frames = null) {
        Metric = metric;
        Value = value;
        Frames = frames;
    }

    internal static Measure? Time(Metric metric, Interval? value) =>
        value is { } d ? new Measure(metric, d.Milliseconds, d.Frames) : null;
}

internal readonly struct Measurements {
    internal const int Capacity = 4;
    private readonly Measure? a, b, c, d;

    internal Measurements(Measure? first, Measure? second = null, Measure? third = null, Measure? fourth = null) {
        a = Valid(first);
        b = Valid(second);
        c = Valid(third);
        d = Valid(fourth);
    }

    private static Measure? Valid(Measure? m) => m.HasValue && double.IsFinite(m.Value.Value) ? m : null;

    internal Measurements Append(Measure sample) {
        if (!a.HasValue) return new(sample, b, c, d);
        if (!b.HasValue) return new(a, sample, c, d);
        if (!c.HasValue) return new(a, b, sample, d);
        if (!d.HasValue) return new(a, b, c, sample);
        throw new InvalidOperationException("Too many measurements in one attempt.");
    }

    internal Measure? Find(Metric metric) {
        for (int i = 0; i < Capacity; i++)
            if (this[i] is { } sample && sample.Metric == metric) return sample;
        return null;
    }

    internal string? Format(bool timing, bool frames) {
        StringBuilder? text = null;
        for (int i = 0; i < Capacity; i++) {
            if (this[i] is not { } sample) continue;
            bool showValue = timing || !sample.Metric.Timed;
            bool showFrames = frames && sample.Frames.HasValue;
            if (!showValue && !showFrames) continue;
            text ??= new StringBuilder();
            if (text.Length != 0) text.AppendLine();
            text.Append(sample.Metric.Label).Append("  ");
            if (showValue) text.Append(sample.Metric.Format(sample.Value));
            if (showFrames && sample.Frames is { } count) {
                if (showValue) text.Append(" (");
                text.Append(count).Append(Math.Abs(count) == 1 ? " frame" : " frames");
                if (showValue) text.Append(')');
            }
        }
        return text?.ToString();
    }

    internal Measure? this[int index] => index switch {
        0 => a, 1 => b, 2 => c, 3 => d, _ => throw new ArgumentOutOfRangeException(nameof(index))
    };
}

internal readonly struct Result(Technique technique, Verdict verdict, string message,
    Measurements measurements, string? compact) {
    internal Technique Technique { get; } = technique;
    internal Verdict Verdict { get; } = verdict;
    internal string Message { get; } = message;
    internal Measurements Measurements { get; } = measurements;
    internal string? Compact { get; } = compact;
}

internal sealed class AttemptHistory {
    internal const int Capacity = 128;
    private readonly Result[] entries = new Result[Capacity];
    private int start;
    internal int Count { get; private set; }

    internal ref readonly Result this[int index] {
        get {
            if ((uint)index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            return ref entries[(start + index) % Capacity];
        }
    }

    internal void Append(in Result result) {
        entries[(start + Count) % Capacity] = result;
        if (Count < Capacity) Count++;
        else start = (start + 1) % Capacity;
    }

    internal void Clear() {
        Array.Clear(entries, 0, Capacity);
        Count = start = 0;
    }
}
