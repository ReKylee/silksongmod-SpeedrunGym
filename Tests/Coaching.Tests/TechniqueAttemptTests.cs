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
        if (resetBeforeDash) attempt.ObserveCooldownReset(0.25f, 0);
        Assert.True(attempt.BeginDash(new(12, 1.04), 1500, false, false));
        if (!resetBeforeDash) attempt.ObserveCooldownReset(0.25f, 0);

        Assert.True(attempt.Active);
        Assert.True(attempt.ResetConfirmed);
        Assert.Equal(250, attempt.RecoveryRemovedMs, 6);
    }

    [Fact]
    public void ResetFromAnOlderNeedleAttackCannotConfirmTheNextCombo() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.ObserveCooldownReset(0.25f, 0);
        attempt.ObserveAttack(new(12, 1.04));
        attempt.BeginDash(new(14, 1.08), 1500, false, false);

        Assert.False(attempt.ResetConfirmed);
        Assert.Equal(0, attempt.RecoveryRemovedMs);
    }

    [Fact]
    public void ASecondDashCannotRestartTheFollowUpTimingOfOneNeedleAttack() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.ObserveCooldownReset(0.25f, 0);
        attempt.BeginDash(new(12, 1.04), 1500, true, false);

        Assert.False(attempt.BeginDash(new(20, 1.2), 1500, true, false));
        Assert.Equal(12, attempt.DashedAt.Frame);
        Assert.Equal(160, attempt.AttackWindow.Complete(new(20, 1.2))!.Value.Milliseconds, 6);
    }

    [Fact]
    public void ExpiredNeedleAttackCannotArmAnotherDashReset() {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));

        Assert.False(attempt.BeginDash(new(100, 3), 1500, true, false));
        Assert.False(attempt.Active);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.1f, 0.2f)]
    public void UnchangedOrIncreasedRecoveryIsNotACooldownReset(float before, float after) {
        var attempt = new NeedleResetAttempt();
        attempt.ObserveAttack(new(10, 1));
        attempt.BeginDash(new(12, 1.04), 1500, false, false);
        attempt.ObserveCooldownReset(before, after);

        Assert.False(attempt.ResetConfirmed);
    }
}
