namespace SpeedrunGym.Coaching;

// A native cooldown reset can arrive without a separate observed dash callback.
internal struct NeedleResetAttempt {
    internal bool Active { get; private set; }
    internal bool DashObserved { get; private set; }
    internal bool ResetConfirmed { get; private set; }
    internal bool AttackRequested;
    internal readonly bool WaitingForAttack => DashObserved || ResetConfirmed;
    internal bool DashWasAirborne { get; private set; }
    internal bool RequestedOnGround { get; private set; }
    internal bool AirDashWasSpent { get; private set; }
    internal bool RecoveryAlreadyEnded { get; private set; }
    internal CoachTime StartedAt { get; private set; }
    private ActionWindow attackWindow;
    private CoachTime? readyAt;
    private CoachInterval? readyDelay;
    internal double RecoveryRemovedMs { get; private set; }

    private CoachTime? lastAttack;
    private double recoveryUntil;

    internal readonly bool AlreadyCounted(CoachTime now) => lastAttack?.Frame == now.Frame;

    // Freeze the last live estimate at dash start. A subsequent swing can replace
    // the timer with its own cooldown before the slash notification runs.
    internal void SampleRecovery(CoachTime now, float remaining) {
        if (lastAttack == null || WaitingForAttack || !(remaining > 0) || float.IsInfinity(remaining)) return;
        recoveryUntil = now.Seconds + remaining;
    }

    internal readonly bool BeatRecovery(CoachTime swing) =>
        DashObserved && swing.Seconds >= StartedAt.Seconds && swing.Seconds < recoveryUntil;

    // The slash can consume eligibility before its notification reaches us. Keep
    // the last positive sample only for that frame, never across a closed window.
    internal void ObserveAvailability(CoachTime now, bool available, bool? queued = null) {
        if (!WaitingForAttack) return;
        if (queued is { } buffered) attackWindow.Observe(now, available, buffered);
        else attackWindow.ObserveAvailability(now, available);
        if (!available) return;
        readyAt = now;
        readyDelay = attackWindow.Complete(now);
    }

    internal readonly CoachInterval? FollowUpDelay(CoachTime swing) =>
        attackWindow.Complete(swing) ?? (readyAt?.Frame == swing.Frame ? readyDelay : null);

    internal readonly CoachInterval? DashToSwing(CoachTime swing) =>
        WaitingForAttack && swing.Seconds >= StartedAt.Seconds ? swing - StartedAt : null;

    internal void ObserveAttack(CoachTime now) {
        this = default;
        lastAttack = now;
    }

    internal void RequestDash(CoachTime now, double associationMs, bool grounded, bool airDashSpent) {
        if (Active || !HasRecentAttack(now, associationMs)) return;
        Start(now);
        RequestedOnGround = grounded;
        AirDashWasSpent = !grounded && airDashSpent;
    }

    internal bool BeginDash(CoachTime now, double associationMs, bool airborne, float cooldownBeforeDash,
        bool attackAvailable, bool attackQueued) {
        if (DashObserved || !HasRecentAttack(now, associationMs)) return false;
        Start(now);
        if (!WaitingForAttack) StartedAt = now;
        SampleRecovery(now, cooldownBeforeDash);
        DashObserved = true;
        DashWasAirborne = airborne;
        RecoveryAlreadyEnded = recoveryUntil > 0 && recoveryUntil <= now.Seconds && !ResetConfirmed;
        AttackRequested |= attackQueued;
        if (!ResetConfirmed) attackWindow.Begin(now, false);
        ObserveAvailability(now, attackAvailable, attackQueued);
        return true;
    }

    internal bool ObserveCooldownReset(CoachTime now, double associationMs, float before, float after) {
        if (!HasRecentAttack(now, associationMs) || !(before > 0) || !(after < before)) return false;
        Start(now);
        if (!WaitingForAttack) {
            StartedAt = now;
            attackWindow.Begin(now, false);
        }
        SampleRecovery(now, before);
        ResetConfirmed = true;
        RecoveryAlreadyEnded = false;
        RecoveryRemovedMs = System.Math.Max(RecoveryRemovedMs, (before - System.Math.Max(0, after)) * 1000d);
        return true;
    }

    private void Start(CoachTime now) {
        if (Active) return;
        Active = true;
        StartedAt = now;
    }

    private readonly bool HasRecentAttack(CoachTime now, double associationMs) {
        if (lastAttack is not { } attacked) return false;
        double elapsed = (now - attacked).Milliseconds;
        return elapsed >= 0 && elapsed <= associationMs;
    }
}
