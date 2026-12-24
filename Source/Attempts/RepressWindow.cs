using SpeedrunGym.Inputs;

namespace SpeedrunGym.Attempts;

internal struct RepressWindow {
    private Tick? opportunity;
    internal Tick? Release { get; private set; }
    internal Interval? Gap { get; private set; }
    internal Interval? Delay { get; private set; }

    internal bool Observe(Tick now, Edge edge, double timeoutMs) {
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
