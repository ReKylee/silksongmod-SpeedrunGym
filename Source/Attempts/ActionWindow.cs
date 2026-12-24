using SpeedrunGym.Inputs;

namespace SpeedrunGym.Attempts;

internal readonly struct ActionSample(bool available, bool queued, bool pressed = false) {
    internal bool Available { get; } = available;
    internal bool Queued { get; } = queued;
    internal bool Pressed { get; } = pressed;
    internal bool Requested => Queued || Pressed;

    internal ActionSample Qualify(bool eligible, bool requested) =>
        new(Available && eligible, Queued && requested, Pressed && requested);
}

// A callback just before execution freezes the timing before the game consumes its queue.
internal readonly struct ActionObservation(Tick time, Control control, ActionSample? sample = null) {
    internal Tick Time { get; } = time;
    internal Control Control { get; } = control;
    internal ActionSample? Sample { get; } = sample;
}

internal struct ActionWindow {
    private Control key;
    private double timeout;
    private Tick? ready, buffer;
    private int lastReady;
    private (int Frame, Interval Delay)? capture;

    internal Tick? Start { get; private set; }
    internal bool Requested { get; private set; }
    internal readonly bool Active => Start.HasValue;
    internal readonly Watch Waiting => Active ? (Watch)(1 << (int)key) : Watch.None;
    internal readonly bool Expired(Tick now) => Active && !now.Within(Start, timeout);

    internal void Begin(Control key, Tick now, ActionSample initial = default, double timeoutMs = 1200) {
        this = default;
        this.key = key;
        timeout = timeoutMs;
        Start = now;
        Sample(now, initial);
    }

    internal void Observe(in ActionObservation observation) {
        if (!Active || key != observation.Control) return;
        if (observation.Sample is { } sample) Sample(observation.Time, sample);
        else Capture(observation.Time);
    }

    private void Sample(Tick now, ActionSample sample) {
        ObserveAvailability(now, sample.Available);
        ObserveQueue(now, sample.Queued, sample.Pressed);
    }

    // Jump eligibility and buffering arrive from separate callbacks.
    internal void ObserveQueue(Tick now, bool queued, bool pressed = false) {
        Requested |= queued || pressed;
        if (queued) buffer ??= now;
        else buffer = pressed ? now : null;
    }

    internal void ObserveAvailability(Tick now, bool available) {
        if (available) {
            ready ??= now;
            lastReady = now.Frame;
        } else {
            if (lastReady == now.Frame && ready.HasValue) Capture(now);
            ready = null;
        }
    }

    private void Capture(Tick now) {
        if (capture?.Frame == now.Frame) return;
        capture = (now.Frame, LiveDelay(now) ?? default);
    }

    internal void DiscardCapture() => capture = null;

    internal readonly Interval? Delay(Tick now) =>
        capture is { } saved && saved.Frame == now.Frame ? saved.Delay : LiveDelay(now);

    internal readonly Interval? LiveDelay(Tick now) =>
        ready is { } opened ? ((buffer ?? now) - opened).NonNegative : null;
}
