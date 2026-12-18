using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class TechniqueAttemptTests {
    [Fact]
    public void CoyoteLaunchRetainsItsDepartureWhenTheJumpCallsLeftGroundAgain() {
        var attempt = new CoyoteJumpAttempt();
        attempt.ObserveGround(new(10, 1), grounded: true, alreadyJumping: false);
        attempt.LeaveGround(new(11, 1.02), alreadyJumping: false);
        attempt.LeaveGround(new(14, 1.08), alreadyJumping: true, groundJumpRequested: true);

        var departureDelay = attempt.Complete(new(14, 1.08));

        Assert.NotNull(departureDelay);
        Assert.Equal(60, departureDelay.Value.Milliseconds, 6);
    }

    [Fact]
    public void SprintLaunchConfirmsCoyoteWithoutAGroundJumpRequest() {
        var attempt = new CoyoteJumpAttempt();
        attempt.ObserveGround(new(10, 1), grounded: true, alreadyJumping: false);
        attempt.LeaveGround(new(11, 1.02), alreadyJumping: false);

        var departureDelay = attempt.Complete(new(14, 1.08));

        Assert.True(departureDelay.HasValue);
        Assert.Equal(60, departureDelay.Value.Milliseconds, 6);
        Assert.Null(attempt.Complete(new(14, 1.08)));
    }

    [Fact]
    public void OrdinaryJumpDoesNotBecomeACoyoteJumpWhenItsFeetLeaveTheGround() {
        var attempt = new CoyoteJumpAttempt();
        attempt.ObserveGround(new(10, 1), grounded: true, alreadyJumping: false);
        attempt.LeaveGround(new(11, 1.02), alreadyJumping: true);

        Assert.Null(attempt.Complete(new(11, 1.02)));
    }

    [Fact]
    public void EnablingCoachingInMidairDoesNotInventALedgeDeparture() {
        var attempt = new CoyoteJumpAttempt();
        attempt.ObserveGround(new(10, 1), grounded: false, alreadyJumping: false);

        Assert.Null(attempt.Complete(new(11, 1.02)));
    }

    [Fact]
    public void LandingClearsThePreviousCoyoteOpportunity() {
        var attempt = new CoyoteJumpAttempt();
        attempt.ObserveGround(new(10, 1), grounded: true, alreadyJumping: false);
        attempt.ObserveGround(new(11, 1.02), grounded: false, alreadyJumping: false);
        attempt.ObserveEligibility(new(11, 1.02), available: true);
        attempt.ObserveEligibility(new(12, 1.04), available: false);
        attempt.MissedPress(new(13, 1.06));
        attempt.ObserveGround(new(14, 1.08), grounded: true, alreadyJumping: false);

        Assert.Null(attempt.LeftGroundAt);
        Assert.Null(attempt.WindowClosedAt);
        Assert.Null(attempt.MissedPressAt);
        Assert.Null(attempt.Complete(new(15, 1.10)));
    }

    [Fact]
    public void CoyoteTimingNeedsAnObservedWindowBeforeReportingLateness() {
        var attempt = new CoyoteJumpAttempt();
        attempt.ObserveGround(new(10, 1), grounded: true, alreadyJumping: false);
        attempt.LeaveGround(new(11, 1.02), alreadyJumping: false);
        attempt.ObserveEligibility(new(12, 1.04), available: false);
        attempt.MissedPress(new(13, 1.06));

        Assert.NotNull(attempt.MissedPressAt);
        Assert.Null(attempt.WindowClosedAt);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NeedleResetAcceptsEitherNativeCallbackOrder(bool resetBeforeDash) {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        if (resetBeforeDash) attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0);
        Assert.True(attempt.BeginDash(new(12, 1.04), 1500, true, 0.25f, false, false));
        if (!resetBeforeDash) attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0);

        Assert.True(attempt.Active);
        Assert.True(attempt.ResetConfirmed);
        Assert.Equal(250, attempt.RecoveryRemovedMs, 6);
    }

    [Fact]
    public void NativeResetStartsTheAttemptWithoutASeparateDashCallback() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));

        Assert.True(attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0));
        attempt.ObserveAvailability(new(13, 1.06), available: false, queued: true);
        attempt.ObserveAvailability(new(15, 1.1), available: true);

        Assert.True(attempt.Active);
        Assert.True(attempt.WaitingForAttack);
        Assert.False(attempt.DashObserved);
        Assert.True(attempt.ResetConfirmed);
        Assert.Equal(0, attempt.FollowUpDelay(new(15, 1.1))!.Value.Milliseconds);
    }

    [Fact]
    public void ResetCallbackDoesNotInventAnImmediateAttackOpportunity() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0);

        Assert.Null(attempt.FollowUpDelay(new(12, 1.04)));
    }

    [Fact]
    public void DashInputWithoutAPrecedingNeedleDoesNotStartPracticeFeedback() {
        var attempt = new NeedleResetAttempt();

        attempt.RequestDash(new(12, 1.04), 1500, grounded: false, airDashSpent: false);

        Assert.False(attempt.Active);
        Assert.False(attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0));
    }

    [Fact]
    public void NativeRecoveryReductionUsesItsObservedAmount() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));

        Assert.True(attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0.125f));

        Assert.True(attempt.ResetConfirmed);
        Assert.Equal(125, attempt.RecoveryRemovedMs, 6);
    }

    [Fact]
    public void GroundedDashInputCanBecomeAnAirDashAfterTheShortJump() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.RequestDash(new(12, 1.04), 1500, grounded: true, airDashSpent: false);
        attempt.ObserveCooldownReset(new(13, 1.06), 1500, 0.20f, 0);
        attempt.BeginDash(new(13, 1.06), 1500, airborne: true, 0.20f, false, false);

        Assert.True(attempt.DashWasAirborne);
        Assert.True(attempt.ResetConfirmed);
        Assert.Equal(13, attempt.StartedAt.Frame);
    }

    [Fact]
    public void GroundDashAndAnAlreadySpentAirDashRetainDifferentCorrectionEvidence() {
        var grounded = new NeedleResetAttempt();
        grounded.ObserveAttack(new(10, 1));
        grounded.RequestDash(new(12, 1.04), 1500, grounded: true, airDashSpent: false);

        var airborne = new NeedleResetAttempt();
        airborne.ObserveAttack(new(10, 1));
        airborne.RequestDash(new(12, 1.04), 1500, grounded: false, airDashSpent: true);

        Assert.True(grounded.Active);
        Assert.True(grounded.RequestedOnGround);
        Assert.False(grounded.WaitingForAttack);
        Assert.True(airborne.Active);
        Assert.True(airborne.AirDashWasSpent);
        Assert.False(airborne.RequestedOnGround);
    }

    [Fact]
    public void DashAfterRecoveryEndedKeepsEvidenceForTheTimingCorrection() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.SampleRecovery(new(11, 1.02), 0.22f);
        attempt.BeginDash(new(30, 1.5), 1500, true, 0, false, false);

        Assert.True(attempt.DashObserved);
        Assert.True(attempt.RecoveryAlreadyEnded);
        Assert.False(attempt.ResetConfirmed);
    }

    [Fact]
    public void ResetFromAnOlderNeedleAttackCannotConfirmTheNextCombo() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.ObserveCooldownReset(new(11, 1.02), 1500, 0.25f, 0);
        attempt.ObserveAttack(new(12, 1.04));
        attempt.BeginDash(new(14, 1.08), 1500, true, 0.25f, false, false);

        Assert.False(attempt.ResetConfirmed);
        Assert.Equal(0, attempt.RecoveryRemovedMs);
    }

    [Fact]
    public void ASecondDashCannotRestartTheFollowUpTimingOfOneNeedleAttack() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0);
        attempt.BeginDash(new(12, 1.04), 1500, true, 0.25f, true, false);

        Assert.False(attempt.BeginDash(new(20, 1.2), 1500, true, 0.25f, true, false));
        Assert.Equal(12, attempt.StartedAt.Frame);
        Assert.Equal(160, attempt.FollowUpDelay(new(20, 1.2))!.Value.Milliseconds, 6);
    }

    [Fact]
    public void ExpiredNeedleAttackCannotArmAnotherDashReset() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));

        Assert.False(attempt.BeginDash(new(100, 3), 1500, true, 0.25f, true, false));
        Assert.False(attempt.ObserveCooldownReset(new(100, 3), 1500, 0.25f, 0));
        Assert.False(attempt.Active);
    }

    [Fact]
    public void FollowUpAttackAlsoArmsTheNextRepeatedReset() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.ObserveCooldownReset(new(12, 1.04), 1500, 0.25f, 0);
        Assert.True(attempt.ResetConfirmed);

        // The next needle attack completes this cycle and starts the next one.
        attempt.ObserveAttack(new(15, 1.1));
        Assert.False(attempt.Active);
        Assert.False(attempt.ResetConfirmed);
        Assert.True(attempt.ObserveCooldownReset(new(17, 1.14), 1500, 0.20f, 0));
        Assert.Equal(200, attempt.RecoveryRemovedMs, 5);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.1f, 0.2f)]
    public void UnchangedOrIncreasedRecoveryIsNotACooldownReset(float before, float after) {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.BeginDash(new(12, 1.04), 1500, true, 0.25f, false, false);
        attempt.ObserveCooldownReset(new(12, 1.04), 1500, before, after);

        Assert.False(attempt.ResetConfirmed);
    }

    [Theory]
    [InlineData(0.21f)]
    [InlineData(0f)]
    public void AnExecutedSlashCanBeatRecoveryWithoutAnObservedTimerWrite(float dashCooldown) {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.SampleRecovery(new(11, 1.02), 0.24f);
        attempt.BeginDash(new(12, 1.05), 1500, true, dashCooldown, false, false);
        attempt.SampleRecovery(new(16, 1.2), 0.5f);

        Assert.True(attempt.BeatRecovery(new(16, 1.2)));
        Assert.False(attempt.ResetConfirmed);
        Assert.False(attempt.BeatRecovery(new(20, 1.31)));
    }

    [Fact]
    public void BufferedInputAndAnUnknownTimerCannotProveAFasterSwing() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.RequestDash(new(11, 1.01), 1500, false, false);
        Assert.False(attempt.BeatRecovery(new(12, 1.02)));
        attempt.BeginDash(new(13, 1.03), 1500, true, 0, false, true);
        Assert.False(attempt.RecoveryAlreadyEnded);
        Assert.False(attempt.BeatRecovery(new(14, 1.04)));
    }

    [Fact]
    public void DuplicateNotificationsAndRepeatedLoopsKeepDistinctSwingEvidence() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        Assert.True(attempt.AlreadyCounted(new(10, 1)));
        attempt.BeginDash(new(12, 1.05), 1500, true, 0.2f, false, false);
        Assert.False(attempt.AlreadyCounted(new(15, 1.15)));
        Assert.True(attempt.BeatRecovery(new(15, 1.15)));
        attempt.ObserveAttack(new(15, 1.15));
        Assert.False(attempt.BeatRecovery(new(16, 1.16)));
        Assert.False(attempt.Active);
    }

    [Fact]
    public void SlashCanConsumeReadinessBeforeItsCallbackInTheSameFrame() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.BeginDash(new(12, 1.04), 1500, true, .25f, false, false);
        attempt.ObserveAvailability(new(15, 1.10), true);
        attempt.ObserveAvailability(new(16, 1.12), true);
        attempt.ObserveAvailability(new(16, 1.12), false);

        Assert.Equal(20, attempt.FollowUpDelay(new(16, 1.12))!.Value.Milliseconds, 6);
        Assert.Null(attempt.FollowUpDelay(new(17, 1.14)));
        Assert.Equal(80, attempt.DashToSwing(new(16, 1.12))!.Value.Milliseconds, 6);
    }

    [Fact]
    public void QueuedFollowUpKeepsItsTimingWhenTheGameConsumesTheQueue() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.BeginDash(new(12, 1.04), 1500, true, .25f, false, true);
        attempt.ObserveAvailability(new(15, 1.10), true);
        attempt.ObserveAvailability(new(15, 1.10), false, false);

        Assert.Equal(0, attempt.FollowUpDelay(new(15, 1.10))!.Value.Milliseconds);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FastResetAlwaysHasAnIntervalEvenWhenNoReadyFrameWasVisible(bool dashCallback) {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.RequestDash(new(11, 1.02), 1500, false, false);
        Assert.Null(attempt.DashToSwing(new(11, 1.02)));
        attempt.ObserveCooldownReset(new(12, 1.04), 1500, .25f, 0);
        if (dashCallback) attempt.BeginDash(new(12, 1.04), 1500, true, 0, false, false);
        attempt.ObserveAvailability(new(20, 1.04), false);

        var swing = new CoachTime(22, 1.075);
        Assert.Null(attempt.FollowUpDelay(swing));
        Assert.Equal(35, attempt.DashToSwing(swing)!.Value.Milliseconds, 6);
        attempt.ObserveAttack(swing);
        Assert.Null(attempt.DashToSwing(swing));
        Assert.Null(attempt.FollowUpDelay(swing));
    }
}
