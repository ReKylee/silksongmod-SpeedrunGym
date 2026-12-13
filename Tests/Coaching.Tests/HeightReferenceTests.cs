using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class HeightReferenceTests {
    [Fact]
    public void FloorContactCannotCalibrateFullPogoTravel() {
        var reference = HeightReference.FromCompletedPogo(2.1, 0.15, 0.3, 0.3, 0.02,
            finishedAboveFloor: false, nativeTimerCompleted: true);

        Assert.Null(reference);
    }

    [Fact]
    public void ACancelledPogoCannotCalibrateEvenNearTheExpectedFinish() {
        var reference = HeightReference.FromCompletedPogo(2.1, 0.15, 0.29, 0.3, 0.02,
            finishedAboveFloor: true, nativeTimerCompleted: false);

        Assert.Null(reference);
    }

    [Fact]
    public void AFullAirbornePogoIncludesSamplingUncertaintyInItsBand() {
        var reference = HeightReference.FromCompletedPogo(2.1, 0.15, 0.31, 0.3, 0.02,
            finishedAboveFloor: true, nativeTimerCompleted: true);

        Assert.True(reference.HasValue);
        Assert.Equal(1.95, reference.Value.Minimum, 6);
        Assert.Equal(2.25, reference.Value.Maximum, 6);
        Assert.Equal(HeightComparison.Below, reference.Value.Compare(1.94));
        Assert.Equal(HeightComparison.Within, reference.Value.Compare(reference.Value.Minimum));
        Assert.Equal(HeightComparison.Within, reference.Value.Compare(reference.Value.Maximum));
        Assert.Equal(HeightComparison.Above, reference.Value.Compare(2.26));
    }

    [Theory]
    [InlineData(0.1)]
    [InlineData(0.8)]
    public void AnIncompleteOrStalledPhaseDoesNotBecomeAReference(double elapsed) {
        Assert.Null(HeightReference.FromCompletedPogo(2.1, 0.15, elapsed, 0.3, 0.02, true, true));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void AShortenedOrInterruptedJumpDoesNotSetTheFullHoldReference(bool held, bool uninterrupted) {
        Assert.Null(HeightReference.FromFullHoldJump(5, 0.02, held, uninterrupted));
    }

    [Fact]
    public void AnObservedFullHoldCanSetAHeightReference() {
        var reference = HeightReference.FromFullHoldJump(5, 0.02, true, true);
        Assert.True(reference.HasValue);
        Assert.Equal(HeightComparison.Within, reference.Value.Compare(5.01));
        Assert.Equal(HeightComparison.Below, reference.Value.Compare(4.9));
    }

    [Theory]
    [InlineData(0, 0.15, 0.3, 0.15)]
    [InlineData(0.3, 0.15, 0.3, 0.15)]
    [InlineData(0, 0.31, 0.3, -0.01)]
    [InlineData(0.3, -0.01, 0.3, -0.01)]
    public void NativeTimerDirectionIsEstablishedFromItsObservedStart(double start, double current,
        double duration, double expectedRemaining) {
        var timer = new PogoPhaseTimer();
        timer.Observe(start, duration);
        timer.Observe(current, duration);
        var remaining = timer.RemainingSeconds;
        Assert.True(remaining.HasValue);
        Assert.Equal(expectedRemaining, remaining.Value, 6);
    }

    [Fact]
    public void AnUnknownNativeTimerOriginDoesNotInventZeroRemainingTime() {
        var timer = new PogoPhaseTimer();
        timer.Observe(0.13, 0.3);
        Assert.Null(timer.RemainingSeconds);
        Assert.False(timer.Completed);
        timer.Observe(0.3, 0.3);
        Assert.True(timer.Completed);
    }

    [Fact]
    public void InvalidOrUnresolvedHeightMeasurementsCannotCreateTargets() {
        Assert.Null(HeightReference.FromCompletedPogo(double.NaN, 0.1, 0.3, 0.3, 0.02, true, true));
        Assert.Null(HeightReference.FromFullHoldJump(double.PositiveInfinity, 0.1, true, true));
        Assert.Null(HeightReference.FromFullHoldJump(0.1, 0.2, true, true));
        var timer = new PogoPhaseTimer();
        timer.Observe(double.NaN, 0.3);
        Assert.Null(timer.RemainingSeconds);
    }

    [Fact]
    public void AGameTimerResetCannotBecomeAnEarlyLandingMeasurement() {
        var timer = new PogoPhaseTimer();
        timer.Observe(0, 0.3);
        timer.Observe(0.25, 0.3);
        timer.Observe(0, 0.3);
        Assert.Null(timer.RemainingSeconds);
        Assert.False(timer.Completed);
        timer.Observe(0.3, 0.3);
        Assert.Null(timer.RemainingSeconds);
    }
}
