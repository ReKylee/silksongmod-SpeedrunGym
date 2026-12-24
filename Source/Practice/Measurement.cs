using SpeedrunGym.Attempts;

namespace SpeedrunGym.Practice;

internal readonly struct Measurement(Metric metric, double value, int? frames = null) {
    internal Metric Metric { get; } = metric;
    internal double Value { get; } = value;
    internal int? Frames { get; } = frames;

    internal static Measurement? Time(Metric metric, Interval? value) =>
        value is { } interval ? new Measurement(metric, interval.Milliseconds, interval.Frames) : null;
}
