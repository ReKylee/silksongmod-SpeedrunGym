using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class TimingTests {
    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void AcceptedBufferDoesNotCountGameQueueWaitAsPlayerDelay(int framesPerSecond) {
        var window = new ActionWindow();
        window.Begin(At(0, framesPerSecond), false);
        window.Observe(At(1, framesPerSecond), false, true);
        window.Observe(At(4, framesPerSecond), true, true);

        var delay = window.Complete(At(5, framesPerSecond));

        Assert.True(delay.HasValue);
        Assert.Equal(0, delay.Value.Frames);
        Assert.Equal(0, delay.Value.Milliseconds);
    }

    [Fact]
    public void QueueSubmittedAfterOpeningRetainsItsActualInputDelay() {
        var window = new ActionWindow();
        window.Begin(new(10, 1), true);
        window.Observe(new(11, 1.025), true, true);

        var delay = window.Complete(new(14, 1.150));

        Assert.True(delay.HasValue);
        Assert.Equal(1, delay.Value.Frames);
        Assert.Equal(25, delay.Value.Milliseconds, 6);
    }

    [Fact]
    public void ExpiredQueueDoesNotMakeALaterManualPressPerfect() {
        var window = new ActionWindow();
        window.Begin(new(1, 0), false);
        window.Observe(new(2, 0.01), false, true);
        window.Observe(new(3, 0.02), false, false);
        window.Observe(new(4, 0.03), true, false);

        var delay = window.Complete(new(7, 0.08));

        Assert.True(delay.HasValue);
        Assert.Equal(3, delay.Value.Frames);
        Assert.Equal(50, delay.Value.Milliseconds, 6);
    }

    [Fact]
    public void AnUnobservedOpportunityDoesNotBecomeAnInventedZero() {
        var window = new ActionWindow();
        Assert.Null(window.Complete(new(10, 1)));
        window.Begin(new(1, 0), false);
        Assert.Null(window.Complete(new(10, 1)));
    }

    [Fact]
    public void ExecutingAfterAClosedSampleDoesNotInventAnOpening() {
        var window = new ActionWindow();
        window.Begin(new(1, 0), false);
        window.Observe(new(4, 0.05), false, true);

        var delay = window.Complete(new(4, 0.05));

        Assert.Null(delay);
    }

    [Fact]
    public void NativeEligibilityCheckCanObserveAnOpeningInsideTheCurrentFrame() {
        var window = new ActionWindow();
        window.Begin(new(1, 0), false);
        window.Observe(new(4, 0.05), false, true);
        window.ObserveAvailability(new(4, 0.05), true);

        var delay = window.Complete(new(4, 0.05));

        Assert.True(delay.HasValue);
        Assert.Equal(0, delay.Value.Milliseconds);
    }

    [Fact]
    public void ClosingAndReopeningAnActionDoesNotUseThePreviousWindow() {
        var window = new ActionWindow();
        window.Begin(new(1, 0), true);
        window.Observe(new(2, 0.1), false, false);
        window.Observe(new(8, 0.8), true, false);

        var delay = window.Complete(new(9, 0.82));

        Assert.True(delay.HasValue);
        Assert.Equal(20, delay.Value.Milliseconds, 6);
    }

    [Fact]
    public void TimingUsesProvidedGameTimeWithoutAssumingAFixedFrameRate() {
        var interval = new CoachTime(6, 1.012) - new CoachTime(4, 1);
        Assert.Equal(2, interval.Frames);
        Assert.Equal(12, interval.Milliseconds, 6);
    }

    [Fact]
    public void ANewAttemptDropsPreviousQueueAndEligibility() {
        var window = new ActionWindow();
        window.Begin(new(1, 0), true);
        window.Observe(new(2, 0.1), true, true);
        window.Begin(new(3, 0.2), false);

        Assert.Null(window.Complete(new(5, 0.3)));
    }

    private static CoachTime At(int frame, int framesPerSecond) => new(frame, (double)frame / framesPerSecond);
}
