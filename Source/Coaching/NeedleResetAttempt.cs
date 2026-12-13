namespace SpeedrunGym.Coaching;

// Cooldown reset callbacks may run before or after the dash's own callback.
internal struct NeedleResetAttempt {
    internal bool Active { get; private set; }
    internal bool ResetConfirmed { get; private set; }
    internal bool AttackRequested;
    internal CoachTime DashedAt { get; private set; }
    internal ActionWindow AttackWindow;
    internal double RecoveryRemovedMs { get; private set; }

    private CoachTime? lastAttack;
    private bool resetSinceAttack;

    internal void ObserveAttack(CoachTime now) {
        this = default;
        lastAttack = now;
    }

    internal bool BeginDash(CoachTime now, double associationMs, bool attackAvailable, bool attackQueued) {
        if (Active) return false;
        if (lastAttack is not { } attacked || (now - attacked).Milliseconds is < 0
            || (now - attacked).Milliseconds > associationMs) return false;
        Active = true;
        DashedAt = now;
        ResetConfirmed = resetSinceAttack;
        AttackRequested = attackQueued;
        AttackWindow.Begin(now, attackAvailable);
        return true;
    }

    internal void ObserveCooldownReset(float before, float after) {
        if (lastAttack is null || before <= 0 || after >= before) return;
        resetSinceAttack = true;
        RecoveryRemovedMs = System.Math.Max(RecoveryRemovedMs, (before - after) * 1000d);
        if (Active) ResetConfirmed = true;
    }
}
