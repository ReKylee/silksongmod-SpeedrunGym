using System;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Attempts;

internal readonly struct Tick(int frame, double seconds) {
    internal int Frame { get; } = frame;
    internal double Seconds { get; } = seconds;

    internal bool Within(Tick? earlier, double ms) =>
        earlier is { } start && Seconds >= start.Seconds && (this - start).Milliseconds <= ms + 1e-6;

    public static Interval operator -(Tick end, Tick start) =>
        new(end.Frame - start.Frame, (end.Seconds - start.Seconds) * 1000);
}

internal readonly struct Interval(int frames, double milliseconds) {
    internal int Frames { get; } = frames;
    internal double Milliseconds { get; } = milliseconds;
    internal Interval NonNegative => new(Math.Max(0, Frames), Math.Max(0, Milliseconds));

    internal static bool WithinMargin(double milliseconds, double marginMs) =>
        double.IsFinite(milliseconds) && Math.Abs(milliseconds) <= marginMs + 1e-6;
}

internal struct ContactSpan {
    internal Tick? Since { get; private set; }

    internal void Observe(Tick now, bool touching) {
        if (touching) Since ??= now;
        else Since = null;
    }

    internal readonly Interval? Duration(Tick now) => now - Since;
}

internal struct RepressWindow {
    private Tick? opportunity;
    internal Tick? Release { get; private set; }
    internal Interval? Gap { get; private set; }
    internal Interval? Delay { get; private set; }

    internal bool Observe(Tick now, Edge edge, double timeoutMs = 250) {
        if (edge == Edge.Released) {
            Reset();
            Release = now;
            return false;
        }
        if (Release is not { } start || now.Frame <= start.Frame) return false;
        if (!now.Within(start, timeoutMs)) {
            Reset();
            return false;
        }
        // At any frame rate the first update after release adds zero delay.
        opportunity ??= now;
        if (edge != Edge.Pressed) return false;
        Gap = now - start;
        Delay = (now - opportunity.Value).NonNegative;
        Release = null;
        return true;
    }

    internal void Reset() => this = default;
}
