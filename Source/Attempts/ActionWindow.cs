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

internal struct ActionWindow {
    private Tick? ready, buffer;
    private int lastReady;
    private (int Frame, Interval Delay)? capture;
    internal Tick? Start { get; private set; }
    internal readonly bool Active => Start.HasValue;
    internal bool Requested { get; private set; }

    internal void Begin(Tick now, bool available = false, bool queued = false, bool requested = false) {
        this = default;
        Start = now;
        lastReady = -1;
        Requested = requested;
        ObserveAvailability(now, available);
        ObserveQueue(now, queued);
    }

    internal void Observe(Tick now, ActionSample sample) {
        ObserveAvailability(now, sample.Available);
        ObserveQueue(now, sample.Queued, sample.Pressed);
    }

    internal void ObserveQueue(Tick now, bool queued, bool pressed = false) {
        Requested |= queued || pressed;
        if (queued) buffer ??= now;
        else buffer = pressed ? now : null;
    }

    internal void ObserveAvailability(Tick now, bool available) {
        if (available) {
            ready ??= now;
            lastReady = now.Frame;
        }
        else {
            // A second poll can see the window close before the postfix arrives.
            if (lastReady == now.Frame && ready.HasValue) BeforeAction(now);
            ready = null;
        }
    }

    internal void BeforeAction(Tick now) {
        if (!Active || capture?.Frame == now.Frame) return;
        capture = (now.Frame, ((buffer ?? now) - (ready ?? now)).NonNegative);
    }

    internal void DiscardCapture() => capture = null;
    internal void ConfirmRequest() => Requested = true;

    internal readonly Interval? Delay(Tick now) =>
        capture is { } saved && saved.Frame == now.Frame ? saved.Delay : LiveDelay(now);

    internal readonly Interval? LiveDelay(Tick now) =>
        ready is { } opened ? ((buffer ?? now) - opened).NonNegative : null;
}

internal struct FollowUp {
    private ActionWindow window;
    private double timeout;
    internal Control Control { get; private set; }
    internal readonly bool Active => window.Active;
    internal readonly Tick? Start => window.Start;
    internal readonly bool Requested => window.Requested;
    internal readonly bool Expired(Tick now) => Active && !now.Within(Start, timeout);

    internal void Begin(Control control, Tick now, double timeoutMs = 1200,
        bool available = false, bool queued = false, bool requested = false) {
        Control = control;
        timeout = timeoutMs;
        window.Begin(now, available, queued, requested);
    }

    internal void Observe(Tick now, Control control, ActionSample sample) {
        if (Active && Control == control) window.Observe(now, sample);
    }

    internal void BeforeAction(Tick now, Control control) {
        if (Control == control) window.BeforeAction(now);
    }

    internal void DiscardCapture() => window.DiscardCapture();
    internal void ConfirmRequest() => window.ConfirmRequest();
    internal readonly Interval? Delay(Tick now) => window.Delay(now);
    internal readonly Interval? LiveDelay(Tick now) => window.LiveDelay(now);
}
