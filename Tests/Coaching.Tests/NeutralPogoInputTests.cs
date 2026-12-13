using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class NeutralPogoInputTests {
    [Fact]
    public void NativeNeutralConfirmationRecoversAReleaseBetweenSamples() {
        var inputs = new NeutralPogoInputs();
        inputs.Observe(false, new(1, 0), false);
        inputs.ConfirmLandingReady(new(2, 0.02));
        inputs.Observe(false, new(3, 0.03), true);

        Assert.True(inputs.PressedAt.HasValue);
        Assert.Equal(0, inputs.AddedDelay!.Value.Milliseconds);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(144)]
    public void MovingOnTheFirstPostLandingInputUpdateHasNoAddedDelay(int frameRate) {
        var inputs = new NeutralPogoInputs();
        inputs.ConfirmLandingReady(new(1, 0));
        inputs.Observe(false, new(2, 1.0 / frameRate), true);

        Assert.Equal(0, inputs.AddedDelay!.Value.Milliseconds);
        Assert.Equal(1.0 / frameRate, inputs.PressedAt!.Value.Seconds);
    }

    [Fact]
    public void ContinuedNeutralAfterTheFirstOpportunityCountsAsPlayerDelay() {
        var inputs = new NeutralPogoInputs();
        inputs.ConfirmLandingReady(new(1, 0));
        inputs.Observe(true, new(2, 0.02), true);
        inputs.Observe(true, new(3, 0.04), true);
        inputs.Observe(false, new(4, 0.06), true);

        Assert.Equal(40, inputs.AddedDelay!.Value.Milliseconds, 6);
    }

    [Fact]
    public void AnEarlyDirectionPressCannotSupplyThePostLandingTimestamp() {
        var inputs = new NeutralPogoInputs();
        inputs.Observe(true, new(1, 0), false);
        inputs.Observe(false, new(2, 0.01), false);
        inputs.ConfirmLandingReady(new(3, 0.02));

        Assert.Null(inputs.PressedAt);
        Assert.Null(inputs.AddedDelay);
        inputs.Observe(false, new(4, 0.03), true);
        Assert.Equal(0.03, inputs.PressedAt!.Value.Seconds);
    }

    [Fact]
    public void AnUnobservedPostLandingUpdateDoesNotInventZeroDelay() {
        var inputs = new NeutralPogoInputs();
        inputs.Observe(true, new(1, 0), false);
        inputs.ConfirmLandingReady(new(2, 0.02));

        Assert.Null(inputs.AddedDelay);
    }
}
