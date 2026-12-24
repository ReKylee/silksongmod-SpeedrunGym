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

// A prefix freezes the queue just before the game consumes it.
internal readonly struct ActionObservation(Tick time, QueuedAction action, ActionSample? sample = null) {
    internal Tick Time { get; } = time;
    internal QueuedAction Action { get; } = action;
    internal ActionSample? Sample { get; } = sample;
}

internal struct ActionWindow {
    private QueuedAction action;
    private double timeout;
    private Tick? firstOpportunity, request;
    private int? lastAvailable;
    private (int Frame, Interval? Delay)? capture;

    internal Tick? Start { get; private set; }
    internal bool Requested { get; private set; }
    internal readonly bool Active => Start.HasValue;
    internal readonly Watch Waiting => Active ? (Watch)(1 << (int)action) : Watch.None;
    internal readonly bool Expired(Tick now) => Active && !now.Within(Start, timeout);

    internal void Begin(QueuedAction action, Tick now, ActionSample initial = default, double timeoutMs = 1200) {
        this = default;
        this.action = action;
        timeout = timeoutMs;
        Start = now;
        Sample(now, initial);
    }

    internal void Observe(in ActionObservation observation) {
        if (!Active || action != observation.Action) return;
        if (observation.Sample is { } sample) Sample(observation.Time, sample);
        else Capture(observation.Time);
    }

    private void Sample(Tick now, ActionSample sample) {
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

    private void Capture(Tick now) {
        if (capture?.Frame != now.Frame) capture = (now.Frame, Elapsed(now));
    }

    internal readonly Interval? Delay(Tick now) =>
        capture is { } saved && saved.Frame == now.Frame ? saved.Delay : Elapsed(now);

    private readonly Interval? Elapsed(Tick now) =>
        firstOpportunity is { } opened ? ((request ?? now) - opened).NonNegative : null;
}
