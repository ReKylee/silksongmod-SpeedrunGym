using Xunit;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Tests;

public sealed class InputModelTests {
    [Fact]
    public void ControlEdgesAreNetChangesWithinEachFrame() {
        var control = new Control("Jump");

        Assert.True(control.Changed(10, true));
        Assert.Equal(Edge.Pressed, control.At(10).Edge);
        Assert.False(control.Changed(10, false));
        Assert.Equal(Edge.None, control.At(10).Edge);
        Assert.False(control.Changed(10, true));
        Assert.Equal(Edge.Pressed, control.At(10).Edge);

        Assert.False(control.Changed(11, true));
        Assert.True(control.Changed(12, false));
        Assert.Equal(Edge.Released, control.At(12).Edge);
    }

    [Fact]
    public void ResetRetainsCurrentHeldStateWithoutAnEdge() {
        var control = new Control("Jump");
        Assert.True(control.Changed(10, true));

        control.Reset(true);

        Assert.True(control.Held);
        Assert.Equal(Edge.None, control.At(10).Edge);
        Assert.Null(control.PendingFrame);
    }
}
