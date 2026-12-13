using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class StepJumpTests {
    [Theory]
    [InlineData(1d / 30)]
    [InlineData(1d / 60)]
    [InlineData(1d / 144)]
    public void NextUpdateRepressHasNoAddedDelayAtAnyFrameRate(double updateSeconds) {
        var inputs = new StepJumpInputs();
        inputs.Observe(ButtonEdge.Released, true, new(1, 0));
        inputs.Observe(ButtonEdge.Pressed, true, new(2, updateSeconds));

        Assert.Equal(0, inputs.RepressLateness!.Value.Milliseconds);
        Assert.Equal(updateSeconds * 1000, inputs.RepressDelay!.Value.Milliseconds, 6);
    }

    [Fact]
    public void DelayedRepressExcludesTheFirstRequiredReleaseUpdate() {
        var inputs = new StepJumpInputs();
        inputs.Observe(ButtonEdge.Released, true, new(1, 0));
        inputs.Observe(ButtonEdge.None, true, new(2, 0.02));
        inputs.Observe(ButtonEdge.Pressed, true, new(3, 0.05));

        Assert.Equal(30, inputs.RepressLateness!.Value.Milliseconds, 6);
        Assert.Equal(50, inputs.RepressDelay!.Value.Milliseconds, 6);
    }

    [Fact]
    public void ASecondReleaseCannotBeHiddenByPressingAgainAtThePeak() {
        var inputs = new StepJumpInputs();
        inputs.Observe(ButtonEdge.Released, true, new(1, 0));
        inputs.Observe(ButtonEdge.Pressed, true, new(2, 0.015));
        inputs.Observe(ButtonEdge.Released, false, new(5, 0.05));
        inputs.Observe(ButtonEdge.Pressed, false, new(10, 0.1));

        Assert.True(inputs.Repressed);
        Assert.True(inputs.HoldBroken);
        Assert.Equal(15, inputs.RepressDelay!.Value.Milliseconds, 6);
    }

    [Fact]
    public void AGameInputClearLeavesTheFollowingHoldUncertain() {
        var inputs = new StepJumpInputs();
        inputs.Observe(ButtonEdge.Released, true, new(1, 0));
        inputs.Observe(ButtonEdge.Pressed, true, new(2, 0.015));
        inputs.OnLogicalReset();

        Assert.True(inputs.HoldUncertain);
        Assert.False(inputs.HoldBroken);
    }

    [Fact]
    public void ReleaseAfterThePeckCannotBeGradedAsAPeckRelease() {
        var inputs = new StepJumpInputs();
        inputs.Observe(ButtonEdge.Released, false, new(1, 0));
        inputs.Observe(ButtonEdge.Pressed, false, new(2, 0.015));

        Assert.True(inputs.Repressed);
        Assert.False(inputs.ReleasedInAnticipation);
    }

    [Fact]
    public void PressWithoutAReleaseDoesNotInventAStepjump() {
        var inputs = new StepJumpInputs();
        inputs.Observe(ButtonEdge.Pressed, true, new(1, 0));

        Assert.False(inputs.Released);
        Assert.False(inputs.Repressed);
        Assert.Null(inputs.RepressDelay);
    }
}
