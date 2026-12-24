using System;

namespace SpeedrunGym.Attempts;

internal readonly struct Interval(int frames, double milliseconds) {
    internal int Frames { get; } = frames;
    internal double Milliseconds { get; } = milliseconds;
    internal Interval NonNegative => new(Math.Max(0, Frames), Math.Max(0, Milliseconds));

    internal static bool WithinMargin(double milliseconds, double marginMs) =>
        double.IsFinite(milliseconds) && Math.Abs(milliseconds) <= marginMs + 1e-6;
}
