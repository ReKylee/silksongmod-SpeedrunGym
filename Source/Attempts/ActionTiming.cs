namespace SpeedrunGym.Attempts;

// Sequences waiting for the same input share its first eligible frame and queue.
internal sealed class ActionTiming {
    private ActionWindow window;
    private int listeners;

    internal bool Active => listeners > 0;
    internal bool Requested => window.Requested;
    internal Tick? Start => window.Start;
    internal Interval? Delay(Tick now) => window.Delay(now);

    internal void Begin(Tick now) {
        if (listeners++ == 0) window.Begin(now);
    }

    internal void End() {
        if (--listeners == 0) window = default;
    }

    internal void Sample(Tick now, ActionSample sample) => window.Sample(now, sample);
    internal void Capture(Tick now) => window.Capture(now);
}
