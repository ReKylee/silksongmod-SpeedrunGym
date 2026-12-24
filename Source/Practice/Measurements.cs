using System;
using System.Text;

namespace SpeedrunGym.Practice;

internal readonly struct Measurements {
    internal const int Capacity = 4;
    private readonly Measurement? a, b, c, d;

    internal Measurements(Measurement? first, Measurement? second = null, Measurement? third = null, Measurement? fourth = null) {
        a = Valid(first);
        b = Valid(second);
        c = Valid(third);
        d = Valid(fourth);
    }

    private static Measurement? Valid(Measurement? m) => m.HasValue && double.IsFinite(m.Value.Value) ? m : null;

    internal Measurements Append(Measurement sample) {
        if (!a.HasValue) return new(sample, b, c, d);
        if (!b.HasValue) return new(a, sample, c, d);
        if (!c.HasValue) return new(a, b, sample, d);
        if (!d.HasValue) return new(a, b, c, sample);
        throw new InvalidOperationException("Too many measurements in one attempt.");
    }

    internal Measurement? Find(Metric metric) {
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

    internal Measurement? this[int index] => index switch {
        0 => a, 1 => b, 2 => c, 3 => d, _ => throw new ArgumentOutOfRangeException(nameof(index))
    };
}
