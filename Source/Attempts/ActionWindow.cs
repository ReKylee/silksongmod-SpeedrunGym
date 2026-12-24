namespace SpeedrunGym.Attempts;

internal readonly struct ActionSample(bool available, bool queued, bool pressed = false) {
    internal bool Available { get; } = available;
    internal bool Queued { get; } = queued;
    internal bool Pressed { get; } = pressed;

    internal ActionSample Qualify(bool eligible, bool requested) =>
        new(Available && eligible, Queued && requested, Pressed && requested);
}

internal struct ActionWindow {
    private double timeout;
    private Tick? firstOpportunity, request;
    private int? lastAvailable;
    private (int Frame, Interval? Delay)? capture;

    internal Tick? Start { get; private set; }
    internal bool Requested { get; private set; }
    internal readonly bool Active => Start.HasValue;
    internal readonly bool Expired(Tick now) => Active && !now.Within(Start, timeout);

    internal void Begin(Tick now, ActionSample initial = default, double timeoutMs = 1200) {
        this = default;
        timeout = timeoutMs;
        Start = now;
        Sample(now, initial);
    }

    internal void Sample(Tick now, ActionSample sample) {
        ObserveAvailability(now, sample.Available);
        ObserveQueue(now, sample.Queued, sample.Pressed);
    }

    // Eligibility and buffering can arrive from separate callbacks.
    internal void ObserveQueue(Tick now, bool queued, bool pressed = false) {
        Requested |= queued || pressed;
        if (queued) request ??= now;
        else request = pressed ? now : null;
    }

    internal void ObserveAvailability(Tick now, bool available) {
        if (available) {
            firstOpportunity ??= now;
            lastAvailable = now.Frame;
        } else if (lastAvailable == now.Frame) {
            Capture(now);
        }
    }

    // Freeze the opportunity just before the game consumes the queue.
    internal void Capture(Tick now) {
        if (!Active) return;
        if (capture?.Frame != now.Frame) capture = (now.Frame, Elapsed(now));
    }

    internal readonly Interval? Delay(Tick now) =>
        capture is { } saved && saved.Frame == now.Frame ? saved.Delay : Elapsed(now);

    private readonly Interval? Elapsed(Tick now) =>
        firstOpportunity is { } opened ? ((request ?? now) - opened).NonNegative : null;
}
