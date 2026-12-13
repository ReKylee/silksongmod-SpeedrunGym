using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class InputTests {
    [Fact]
    public void HeldInputOnEnableDoesNotInventAPress() {
        var button = new ButtonTracker();
        Assert.Equal(ButtonEdge.None, button.Observe(true));
        Assert.Equal(ButtonEdge.None, button.Observe(true));
        Assert.Equal(ButtonEdge.Released, button.Observe(false));
        Assert.Equal(ButtonEdge.Pressed, button.Observe(true));
    }

    [Fact]
    public void GameGeneratedClearAndHeldReregistrationAreNotAReleaseRepress() {
        var button = new ButtonTracker();
        button.Observe(false);
        Assert.Equal(ButtonEdge.Pressed, button.Observe(true));
        button.IgnoreLogicalReset();

        Assert.Equal(ButtonEdge.None, button.Observe(false));
        Assert.Equal(ButtonEdge.None, button.Observe(true));
        Assert.Equal(ButtonEdge.Released, button.Observe(false));
        Assert.Equal(ButtonEdge.Pressed, button.Observe(true));
    }

    [Fact]
    public void AnAmbiguousReleaseDuringLogicalResetIsLeftUngraded() {
        var button = new ButtonTracker();
        button.Observe(true);
        button.IgnoreLogicalReset();

        Assert.Equal(ButtonEdge.None, button.Observe(false));
        Assert.Equal(ButtonEdge.None, button.Observe(false));
        Assert.Equal(ButtonEdge.None, button.Observe(true));
        Assert.Equal(ButtonEdge.Released, button.Observe(false));
    }

    [Fact]
    public void ResetDuringAnIdleInputDoesNotSwallowTheNextRealPress() {
        var button = new ButtonTracker();
        button.Observe(false);
        button.IgnoreLogicalReset();

        Assert.Equal(ButtonEdge.Pressed, button.Observe(true));
    }

    [Fact]
    public void RepeatedLogicalClearsDoNotCancelSuppressionOfAHeldButton() {
        var button = new ButtonTracker();
        button.Observe(false);
        button.Observe(true);
        button.IgnoreLogicalReset();
        Assert.Equal(ButtonEdge.None, button.Observe(false));
        button.IgnoreLogicalReset();
        Assert.Equal(ButtonEdge.None, button.Observe(false));
        Assert.Equal(ButtonEdge.None, button.Observe(true));
    }
}
