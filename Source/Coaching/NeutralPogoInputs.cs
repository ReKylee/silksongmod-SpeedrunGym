namespace SpeedrunGym.Coaching;

internal struct NeutralPogoInputs {
    private bool released;
    private CoachTime? firstMovementUpdate;
    internal CoachTime? PressedAt { get; private set; }

    internal readonly CoachInterval? AddedDelay => PressedAt is { } pressed && firstMovementUpdate is { } available
        ? (pressed - available).NonNegative : null;

    internal void Observe(bool neutral, CoachTime now, bool landingReady) {
        if (landingReady) firstMovementUpdate ??= now;
        if (neutral) {
            released = true;
            if (!landingReady) PressedAt = null;
        } else if (released) {
            PressedAt ??= now;
        }
    }

    internal void ConfirmLandingReady(CoachTime now) {
        // Native idle confirms neutral even when no input sample caught the release.
        // A pogo that finished before landing also permits movement immediately.
        released = true;
        if (PressedAt is { } early && early.Seconds < now.Seconds) PressedAt = null;
    }
}
