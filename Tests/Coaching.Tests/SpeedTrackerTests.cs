using SpeedrunGym.Source.Speedometer;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class SpeedTrackerTests {
    [Theory]
    [InlineData(12f)]
    [InlineData(-12f)]
    public void HorizontalSpeedHasTheSameValueInEitherDirection(float velocityX) {
        var tracker = new SpeedTracker();

        Assert.True(tracker.Observe(velocityX, 0));

        Assert.Equal(12, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(12, tracker.Top(SpeedMeasurement.Horizontal));
    }

    [Fact]
    public void TotalSpeedIncludesBothVelocityComponents() {
        var tracker = new SpeedTracker();

        Assert.True(tracker.Observe(-3, 4));

        Assert.Equal(3, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(5, tracker.Current(SpeedMeasurement.Total));
    }

    [Fact]
    public void ModePeaksComeFromTheirOwnObservedSpeeds() {
        var tracker = new SpeedTracker();
        tracker.Observe(12, 0);
        tracker.Observe(0, 20);

        Assert.Equal(12, tracker.Top(SpeedMeasurement.Horizontal));
        Assert.Equal(20, tracker.Top(SpeedMeasurement.Total));
        Assert.Equal(0, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(20, tracker.Current(SpeedMeasurement.Total));
    }

    [Fact]
    public void ClearingTheCurrentSamplePreservesSessionPeaks() {
        var tracker = new SpeedTracker();
        tracker.Observe(3, 4);

        tracker.ClearCurrent();

        Assert.Equal(0, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(0, tracker.Current(SpeedMeasurement.Total));
        Assert.Equal(3, tracker.Top(SpeedMeasurement.Horizontal));
        Assert.Equal(5, tracker.Top(SpeedMeasurement.Total));
    }

    [Fact]
    public void ResettingThePeaksKeepsTheCurrentSampleAndStartsANewRecord() {
        var tracker = new SpeedTracker();
        tracker.Observe(12, 5);

        tracker.ResetTop();

        Assert.Equal(0, tracker.Top(SpeedMeasurement.Horizontal));
        Assert.Equal(0, tracker.Top(SpeedMeasurement.Total));
        Assert.Equal(12, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(13, tracker.Current(SpeedMeasurement.Total));

        tracker.Observe(3, 4);

        Assert.Equal(3, tracker.Top(SpeedMeasurement.Horizontal));
        Assert.Equal(5, tracker.Top(SpeedMeasurement.Total));
    }

    [Theory]
    [InlineData(float.NaN, 0f)]
    [InlineData(0f, float.NaN)]
    [InlineData(float.PositiveInfinity, 0f)]
    [InlineData(0f, float.NegativeInfinity)]
    [InlineData(float.MaxValue, float.MaxValue)]
    public void InvalidSamplesLeaveAllValuesUnchanged(float velocityX, float velocityY) {
        var tracker = new SpeedTracker();
        tracker.Observe(12, 5);
        tracker.Observe(3, 4);

        Assert.False(tracker.Observe(velocityX, velocityY));

        Assert.Equal(3, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(5, tracker.Current(SpeedMeasurement.Total));
        Assert.Equal(12, tracker.Top(SpeedMeasurement.Horizontal));
        Assert.Equal(13, tracker.Top(SpeedMeasurement.Total));
    }

    [Fact]
    public void FiniteVelocityDoesNotOverflowDuringTheMagnitudeCalculation() {
        var tracker = new SpeedTracker();

        Assert.True(tracker.Observe(float.MaxValue, 0));

        Assert.Equal(float.MaxValue, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(float.MaxValue, tracker.Current(SpeedMeasurement.Total));
    }

    [Fact]
    public void BriefPeaksRemainAvailableAfterSlowerSamples() {
        var tracker = new SpeedTracker();
        tracker.Observe(8, 0);
        tracker.Observe(-30, 0);
        tracker.Observe(8, 0);
        tracker.Observe(0, 0);

        Assert.Equal(0, tracker.Current(SpeedMeasurement.Horizontal));
        Assert.Equal(30, tracker.Top(SpeedMeasurement.Horizontal));
        Assert.Equal(30, tracker.Top(SpeedMeasurement.Total));
    }
}
