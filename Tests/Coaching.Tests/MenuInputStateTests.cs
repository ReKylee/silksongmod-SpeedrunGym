using SpeedrunGym.Source.Menu;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class MenuInputStateTests {
    [Fact]
    public void InactiveMenuLeavesGameInputAlone() {
        var state = new MenuInputState();

        Assert.False(state.IsOpen);
        Assert.False(state.BlocksGameInput);
        Assert.False(state.ShouldRelease(0));
    }

    [Fact]
    public void CloseInputStaysBlockedUntilTheNextFrame() {
        var state = new MenuInputState();
        state.Open(5);
        state.Close(10);

        Assert.False(state.IsOpen);
        Assert.True(state.BlocksGameInput);
        Assert.False(state.ShouldRelease(10));
        Assert.True(state.ShouldRelease(11));

        state.Release();
        Assert.False(state.BlocksGameInput);
        Assert.False(state.ShouldRelease(11));
    }

    [Fact]
    public void RepeatedCloseDoesNotExtendTheInputBlock() {
        var state = new MenuInputState();
        state.Open(5);
        state.Close(10);
        state.Close(11);

        Assert.True(state.ShouldRelease(11));
    }

    [Fact]
    public void ReopeningCancelsThePreviousCloseFrame() {
        var state = new MenuInputState();
        state.Open(5);
        state.Close(10);
        state.Release();
        state.Open(10);

        Assert.True(state.IsOpen);
        Assert.True(state.BlocksGameInput);
        Assert.False(state.ShouldRelease(11));
    }

    [Fact]
    public void ForcedReleaseRestoresInputWithoutWaitingForAnotherFrame() {
        var state = new MenuInputState();
        state.Open(5);
        state.Release();

        Assert.False(state.IsOpen);
        Assert.False(state.BlocksGameInput);
    }

    [Fact]
    public void OpeningInputCannotActivateAMenuControl() {
        var state = new MenuInputState();
        state.Open(5);

        Assert.True(state.BlocksGameInput);
        Assert.False(state.AllowsMenuInput(5));
        Assert.True(state.AllowsMenuInput(6));

        state.Close(8);
        Assert.False(state.AllowsMenuInput(8));
    }
}
