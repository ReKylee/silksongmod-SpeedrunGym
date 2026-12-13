namespace SpeedrunGym.Coaching;

// Sprint's buffered launch does not need to call HeroJump(bool).
internal struct CoyoteJumpAttempt {
    private bool wasGrounded;
    private bool sawOpportunity;

    internal CoachTime? LeftGroundAt { get; private set; }
    internal CoachTime? WindowClosedAt { get; private set; }
    internal CoachTime? MissedPressAt { get; private set; }

    internal void ObserveGround(CoachTime now, bool grounded, bool alreadyJumping) {
        if (grounded) ClearAttempt();
        else if (alreadyJumping) ClearAttempt();
        else if (wasGrounded && !alreadyJumping) LeftGroundAt ??= now;
        wasGrounded = grounded;
    }

    internal void LeaveGround(CoachTime now, bool alreadyJumping, bool groundJumpRequested = false) {
        // A coyote launch can call LeftGround again after its earlier ledge departure.
        if (groundJumpRequested && LeftGroundAt is not null) return;
        if (alreadyJumping) ClearAttempt();
        else if (wasGrounded) LeftGroundAt ??= now;
        wasGrounded = false;
    }

    internal void ObserveEligibility(CoachTime now, bool available) {
        if (LeftGroundAt is null) return;
        if (available) {
            sawOpportunity = true;
            WindowClosedAt = null;
        } else if (sawOpportunity) WindowClosedAt ??= now;
    }

    internal void MissedPress(CoachTime now) {
        if (LeftGroundAt is not null) MissedPressAt = now;
    }

    internal void ClearPress() => MissedPressAt = null;

    internal CoachInterval? Complete(CoachTime now) {
        var delay = LeftGroundAt is { } departure ? now - departure : (CoachInterval?)null;
        ClearAttempt();
        wasGrounded = false;
        return delay;
    }

    private void ClearAttempt() {
        LeftGroundAt = WindowClosedAt = MissedPressAt = null;
        sawOpportunity = false;
    }
}
