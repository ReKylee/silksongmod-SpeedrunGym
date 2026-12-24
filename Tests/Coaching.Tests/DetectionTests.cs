using Xunit;
using SpeedrunGym.Attempts;
using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;

namespace SpeedrunGym.Tests;

public sealed class DetectionTests {
    [Fact]
    public void ACancelledQueueCannotMoveALaterPressToTheStartOfTheWindow() {
        var window = new ActionWindow();
        window.Begin(new(1, 0), queued: true);
        window.Observe(new(2, .01), new(true, false));
        window.Observe(new(4, .03), new(true, true));
        var swing = new Tick(5, .04);
        window.Observe(swing, new(true, true));
        window.Observe(swing, new(false, false));
        Assert.Equal(2, window.Delay(swing)?.Frames);
    }

    [Fact]
    public void ClearingLogicalInputDoesNotFakeAStepjumpRelease() {
        var sprint = new ButtonTracker();
        var step = new StepBuffer();
        sprint.Sample(true, false);
        sprint.Cleared();
        sprint.Sample(false, false);
        step.Observe(new(1, .01), sprint.Current.Edge, Edge.Pressed, true);
        Assert.False(step.Consume(new(2, .02)));
        sprint.Sample(true, true);
        sprint.Sample(false, true);
        step.Observe(new(3, .03), sprint.Current.Edge, Edge.Pressed, true);
        Assert.True(step.Consume(new(4, .04)));
    }

    [Fact]
    public void AnEarlySwingCanProveAResetWithoutACooldownCallback() {
        var recovery = new NailRecovery();
        recovery.Start(new(1, 0), true);
        recovery.AirDash(new(5, .08), .1f, false);
        Assert.True(recovery.Confirmed(new(7, .12)));
        Assert.False(recovery.Confirmed(new(11, .20)));
    }

    [Fact]
    public void CircletHitsMustDamageTheSameTarget() {
        var hits = new TargetHits();
        hits.Record(1, Strike.Pogo, 5);
        hits.Record(2, Strike.Circlet, 5);
        hits.Record(1, Strike.Circlet, 0);
        Assert.False(hits.SameTarget(Strike.Pogo | Strike.Circlet));
        hits.Record(1, Strike.Left, 5);
        Assert.True(hits.SameTarget(Strike.Pogo | Strike.Circlet));
    }
}
