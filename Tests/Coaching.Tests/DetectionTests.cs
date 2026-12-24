using System.Linq;
using Xunit;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Tests;

public sealed class DetectionTests {
    [Fact]
    public void ACancelledQueueCannotMoveALaterPressToTheStartOfTheWindow() {
        var attack = new ActionTiming();
        var start = new Tick(1, 0);
        attack.Begin(start);
        attack.Sample(start, new(false, true));
        attack.Sample(new(2, .01), new(true, false));
        attack.Sample(new(4, .03), new(true, true));
        var swing = new Tick(5, .04);
        attack.Sample(swing, new(true, true));
        attack.Sample(swing, new(false, false));
        Assert.Equal(2, attack.Delay(swing)?.Frames);
    }

    [Fact]
    public void ClearingLogicalInputDoesNotFakeAStepjumpRelease() {
        var session = new PracticeSession(default) { Abilities = Ability.Dash };
        var step = session.Sprints;
        var sprint = session.Inputs.Dash;
        sprint.Commit(0, true);
        sprint.Commit(1, false);
        sprint.Commit(1, true);
        step.BeginDash(new(1, .01));
        step.DipInput(new(1, .01), sprint.At(1).Edge, new(Edge.Pressed), true);
        Assert.False(step.DipStart(new(2, .02)));

        sprint.Commit(3, false);
        step.BeginDash(new(3, .03));
        step.DipInput(new(3, .03), sprint.At(3).Edge, new(Edge.Pressed), true);
        Assert.True(step.DipStart(new(4, .04)));
    }

    [Fact]
    public void ClearingJumpInputMarksStepjumpTimingUncertain() {
        var sprints = new SprintJumps(new PracticeInputs());
        sprints.BeginDash(new(0, 0));
        sprints.DipInput(new(1, .01), Edge.Released, default, true);
        sprints.DipInput(new(2, .02), Edge.None, new(Edge.Pressed), true);
        Assert.True(sprints.DipStart(new(3, .03)));
        sprints.DipInput(new(4, .04), Edge.None, new(Edge.Released), true);
        sprints.DipInput(new(5, .05), Edge.None, new(Edge.Pressed, new(0, 0), new(1, 10)), true);
        sprints.SprintTakeoff(new(6, .06), true);

        sprints.InputCleared();

        var rise = new JumpRise(0, true);
        rise.Sample(6);
        var peak = sprints.SprintTop(rise, level: false, held: true).Peak;
        Assert.True(peak.Uncertain);
    }

    [Fact]
    public void AnEarlySwingCanProveAResetWithoutACooldownCallback() {
        Assert.Equal(Verdict.Good, SwingAt(new(7, .12)));
        Assert.Equal(Verdict.Observed, SwingAt(new(11, .20)));

        static Verdict SwingAt(Tick followUp) {
            var session = new PracticeSession(default) { Abilities = Ability.Dash };
            var reset = session.Techniques.Single(t => t.Id == "needle-reset");
            reset.Enabled = true;
            session.Connect();

            session.BeginFrame(new(5, .08));
            session.Inputs.Attack.Performed.Emit(new(session.Now, Direction.Side, true, true, .1f));
            session.BeginFrame(new(6, .10));
            session.Inputs.Dash.Performed.Emit(new(session.Now, airborne: true, grounded: false, downward: false,
                facingRight: true, binding: false, protection: false, cooldown: 0));
            session.BeginFrame(followUp);
            session.Inputs.Attack.Timing.Sample(followUp, new(true, false, pressed: true));
            session.Inputs.Attack.Performed.Emit(new(followUp, Direction.Side, true, true, .1f));
            return reset.History[0].Verdict;
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ANativeCooldownResetConfirmsANailResetRegardlessOfCallbackOrder(bool resetBeforeDash) {
        var session = new PracticeSession(default) { Abilities = Ability.Dash };
        var reset = session.Techniques.Single(t => t.Id == "needle-reset");
        reset.Enabled = true;
        session.Connect();

        session.BeginFrame(new(5, .08));
        session.Inputs.Attack.Performed.Emit(new(session.Now, Direction.Side, true, true, .1f));
        session.BeginFrame(new(6, .10));
        if (resetBeforeDash) session.Inputs.AttackCooldownReset.Emit(session.Now);
        session.Inputs.Dash.Performed.Emit(new(session.Now, airborne: true, grounded: false, downward: false,
            facingRight: true, binding: false, protection: false, cooldown: 0));
        if (!resetBeforeDash) {
            session.BeginFrame(new(7, .11));
            session.Inputs.AttackCooldownReset.Emit(session.Now);
        }

        var followUp = new Tick(11, .20);
        session.BeginFrame(followUp);
        session.Inputs.Attack.Timing.Sample(session.Now, new(true, false, pressed: true));
        session.Inputs.Attack.Performed.Emit(new(session.Now, Direction.Side, true, true, .1f));

        Assert.Equal(Verdict.Good, reset.History[0].Verdict);

        session.BeginFrame(new(15, .25));
        session.Inputs.AttackCooldownReset.Emit(session.Now);
        session.BeginFrame(new(20, .30));
        session.Inputs.Attack.Performed.Emit(new(session.Now, Direction.Side, true, true, .1f));
        session.BeginFrame(new(21, .32));
        session.Inputs.Dash.Performed.Emit(new(session.Now, airborne: true, grounded: false, downward: false,
            facingRight: true, binding: false, protection: false, cooldown: 0));
        var unconfirmed = new Tick(32, .44);
        session.BeginFrame(unconfirmed);
        session.Inputs.Attack.Timing.Sample(session.Now, new(true, false, pressed: true));
        session.Inputs.Attack.Performed.Emit(new(session.Now, Direction.Side, true, true, .1f));

        Assert.Equal(Verdict.Observed, reset.History[1].Verdict);
    }

    [Fact]
    public void CircletHitsMustDamageTheSameTarget() {
        var window = new CircletWindow();
        var hits = window.Hits;
        hits.Record(1, Strike.Pogo, 5);
        hits.Record(2, Strike.Circlet, 5);
        hits.Record(1, Strike.Circlet, 0);
        Assert.False(new CircletStrike(window).SameTarget(Strike.Pogo | Strike.Circlet));
        hits.Record(1, Strike.Left, 5);
        Assert.True(new CircletStrike(window).SameTarget(Strike.Pogo | Strike.Circlet));
    }
}
