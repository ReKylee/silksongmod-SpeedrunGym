using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class PerformanceTests {
    [Fact]
    public void MultipleInputPhasesStillCountAsOneAttempt() {
        var history = new AttemptHistory();
        history.Record(new(CoachVerdict.Almost, "Jump sooner", null,
            new(CoachMetric.HeightAlignment, -5), new(CoachMetric.Direction, 12), new(CoachMetric.Jump, 60)));

        Assert.Equal(1, history.Count);
        Assert.True(history.HasMetric(CoachMetric.HeightAlignment));
        Assert.True(history.HasMetric(CoachMetric.Direction));
        Assert.True(history.HasMetric(CoachMetric.Jump));
        Assert.Equal(1, history.Summarize(CoachMetric.Direction, 20).InMargin);
        Assert.Equal(0, history.Summarize(CoachMetric.Jump, 20).InMargin);
        Assert.Equal(1, history.Summarize(CoachMetric.Jump, 20).Almost);
    }

    [Fact]
    public void UnknownTimingDoesNotImproveTheTimingScore() {
        var history = new AttemptHistory();
        history.Record(new(CoachVerdict.Good, "Reset confirmed", null, null));
        history.Record(new(CoachVerdict.Observed, "Hit registered", null, null));
        history.Record(new(CoachVerdict.Almost, "Attack sooner", null, new(CoachMetric.Attack, 80)));

        var summary = history.Summarize(CoachMetric.Attack, 20);

        Assert.Equal(1, summary.Good);
        Assert.Equal(1, summary.Observed);
        Assert.Equal(1, summary.Measured);
        Assert.Equal(0, summary.InMargin);
        Assert.Equal(80, summary.AverageOffsetMs);
    }

    [Fact]
    public void DifferentInputPhasesHaveSeparateTimingSummaries() {
        var history = new AttemptHistory();
        history.Record(new(CoachVerdict.Almost, "Jump sooner", null, new(CoachMetric.Jump, 60)));
        history.Record(new(CoachVerdict.Good, "Direction resumed", null, new(CoachMetric.Direction, 10)));

        var jump = history.Summarize(CoachMetric.Jump, 20);
        var direction = history.Summarize(CoachMetric.Direction, 20);

        Assert.Equal(0, jump.InMargin);
        Assert.Equal(1, direction.InMargin);
        Assert.Equal(60, jump.AverageOffsetMs);
        Assert.Equal(10, direction.AverageOffsetMs);
    }

    [Fact]
    public void ChangingPracticeMarginDoesNotRewriteRecordedOutcomes() {
        var history = new AttemptHistory();
        history.Record(new(CoachVerdict.Almost, "Dash sooner", null, new(CoachMetric.Dash, 25)));

        Assert.Equal(0, history.Summarize(CoachMetric.Dash, 15).InMargin);
        Assert.Equal(1, history.Summarize(CoachMetric.Dash, 30).InMargin);
        Assert.Equal(CoachVerdict.Almost, history[0].Verdict);
    }

    [Fact]
    public void OldAttemptsAreEvictedWithoutMixingChronologicalOrder() {
        var history = new AttemptHistory();
        for (int i = 0; i < AttemptHistory.Capacity + 5; i++)
            history.Record(new(CoachVerdict.Good, i.ToString(), null, new(CoachMetric.Jump, i)));

        Assert.Equal(AttemptHistory.Capacity, history.Count);
        Assert.Equal("5", history[0].Message);
        Assert.Equal((AttemptHistory.Capacity + 4).ToString(), history[history.Count - 1].Message);
        history.Clear();
        Assert.Equal(0, history.Count);
        Assert.False(history.HasMetric(CoachMetric.Jump));
    }

    [Theory]
    [InlineData(-20, 20, true)]
    [InlineData(20, 20, true)]
    [InlineData(-21, 20, false)]
    [InlineData(21, 20, false)]
    [InlineData(0, 0, true)]
    [InlineData(1, 0, false)]
    public void TimingMarginIncludesBothBoundaries(double offset, double margin, bool expected) {
        Assert.Equal(expected, new CoachMeasurement(CoachMetric.Release, offset).IsWithin(margin));
    }

    [Fact]
    public void NonFiniteMeasurementsAreKeptOutOfGraphs() {
        var history = new AttemptHistory();
        history.Record(new(CoachVerdict.Observed, "Reference unavailable", null, new(CoachMetric.Jump, double.NaN)));
        history.Record(new(CoachVerdict.Observed, "Reference unavailable", null, new(CoachMetric.Jump, double.PositiveInfinity)));

        Assert.False(history.HasMetric(CoachMetric.Jump));
        Assert.Equal(0, history.Summarize(CoachMetric.Jump, 30).Measured);
        Assert.Equal(2, history.Count);
    }

    [Fact]
    public void ElapsedDashTimeAndInputLatenessAreSeparateMeasurements() {
        var history = new AttemptHistory();
        history.Record(new CoachAttempt(CoachVerdict.Good, "Reset", null,
            new CoachMeasurement(CoachMetric.FollowUp, 10),
            new CoachMeasurement(CoachMetric.DashToSwing, 100)));
        history.Record(new CoachAttempt(CoachVerdict.Observed, "Reset", null,
            new CoachMeasurement(CoachMetric.DashToSwing, 120)));

        var followUp = history.Summarize(CoachMetric.FollowUp, 20);
        var elapsed = history.Summarize(CoachMetric.DashToSwing, 250);
        Assert.Equal(1, followUp.Measured);
        Assert.Equal(1, followUp.InMargin);
        Assert.Equal(2, elapsed.Measured);
        Assert.Equal(110, elapsed.AverageOffsetMs);
        Assert.Equal(0, elapsed.InMargin);
    }
}
