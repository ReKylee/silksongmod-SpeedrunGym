using System;

namespace SpeedrunGym.Coaching;

internal enum CoachVerdict {
    Good,
    Almost,
    Missed,
    Observed,
    Interrupted,
}

internal readonly partial struct CoachTime {
    internal CoachTime(int frame, double seconds) {
        Frame = frame;
        Seconds = seconds;
    }

    internal int Frame { get; }
    internal double Seconds { get; }

    public static CoachInterval operator -(CoachTime later, CoachTime earlier) =>
        new(later.Frame - earlier.Frame, (later.Seconds - earlier.Seconds) * 1000);
}

internal readonly partial struct CoachInterval {
    internal CoachInterval(int frames, double milliseconds) {
        Frames = frames;
        Milliseconds = milliseconds;
    }

    internal int Frames { get; }
    internal double Milliseconds { get; }
    internal CoachInterval NonNegative => new(Math.Max(0, Frames), Math.Max(0, Milliseconds));

}

// Measures one action against the game's observed eligibility. Time spent in a native
// input queue is separate from the player's delay and never lowers the verdict.
internal struct ActionWindow {
    private CoachTime? openedAt;
    private CoachTime? queuedAt;

    internal void Begin(CoachTime now, bool available) {
        openedAt = available ? now : null;
        queuedAt = null;
    }

    internal void Observe(CoachTime now, bool available, bool queued) {
        ObserveAvailability(now, available);

        if (queued) queuedAt ??= now;
        else queuedAt = null;
    }

    internal void ObserveAvailability(CoachTime now, bool available) {
        if (available) openedAt ??= now;
        else openedAt = null;
    }

    internal readonly CoachInterval? Complete(CoachTime executedAt) {
        if (openedAt is not { } opened) return null;
        return ((queuedAt ?? executedAt) - opened).NonNegative;
    }
}

internal enum ButtonEdge {
    None,
    Pressed,
    Released,
}

// ClearJumpInputState is a game-generated reset. Until a held input registers again,
// its false value is not evidence that the player released the physical button.
internal struct ButtonTracker {
    private bool initialized;
    private bool wasPressed;
    private bool awaitingHeldInput;

    internal void IgnoreLogicalReset() {
        awaitingHeldInput |= wasPressed;
    }

    internal ButtonEdge Observe(bool pressed) {
        if (!initialized || awaitingHeldInput) {
            initialized = true;
            wasPressed = pressed;
            if (pressed) awaitingHeldInput = false;
            return ButtonEdge.None;
        }

        var edge = pressed == wasPressed ? ButtonEdge.None : pressed ? ButtonEdge.Pressed : ButtonEdge.Released;
        wasPressed = pressed;
        return edge;
    }
}
