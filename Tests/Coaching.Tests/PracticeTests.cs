using System.Linq;
using Xunit;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Tests;

public sealed class PracticeTests {
    private readonly PracticeSession session = new(default) { Abilities = Ability.Dash | Ability.WallJump | Ability.Downspike };

    private Technique Track(string id) {
        var technique = session.Techniques.Single(t => t.Id == id);
        technique.Enabled = true;
        return technique;
    }

    private Tick Frame(int frame, double? seconds = null) {
        session.BeginFrame(new(frame, seconds ?? frame * .01));
        return session.Now;
    }

    private static ulong FirstSteps(int count) => (1UL << count) - 1;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TripleHitWaitsForBothMiddleActions(bool jumpFirst) {
        var triple = Track("triple-hit");
        var pair = Track("dash-slash-reset");
        var route = triple.Preferred;
        session.Pin = route;
        session.Connect();

        session.Inputs.SprintStarted.Emit(Frame(1));
        session.Inputs.SprintAttack.Emit(session.Now);
        session.Inputs.Dash.Released.Emit(session.Now);
        session.Inputs.Dash.Performed.Emit(new(Frame(2), airborne: false, grounded: true, downward: false,
            facingRight: true, binding: false, protection: false, cooldown: 0, reset: false));
        session.Inputs.Attack.Timing.Sample(Frame(3), new(true, false));
        if (jumpFirst) session.Inputs.Jump.Performed.Emit(new(Frame(4), false, false));
        session.Inputs.Attack.Performed.Emit(new(Frame(5), Direction.Side, jumpFirst, true, .2f));
        if (!jumpFirst) session.Inputs.Jump.Performed.Emit(new(Frame(6), false, false));
        Assert.Equal(FirstSteps(5), route.Matched);

        session.Inputs.Dash.Performed.Emit(new(Frame(7), airborne: true, grounded: false, downward: false,
            facingRight: true, binding: false, protection: false, cooldown: 0, reset: false));
        session.Inputs.Attack.Timing.Sample(session.Now, new(false, true));
        session.Inputs.Attack.Timing.Sample(Frame(8), new(true, true));
        session.Inputs.Attack.Performed.Emit(new(session.Now, Direction.Side, true, true, .2f));
        Assert.Equal(FirstSteps(route.Steps.Count), route.Matched);
        Assert.Equal(0, pair.History.Count);
        var result = triple.History[0];
        Assert.Equal(Verdict.Good, result.Verdict);
        Assert.Equal(2, result.Measurements[0]?.Frames);
        Assert.Equal(0, result.Measurements[1]?.Frames);
    }

    [Fact]
    public void APracticePinCanExpireWithoutRecordingAnAttempt() {
        var pair = session.Techniques.Single(t => t.Id == "dash-slash-reset");
        var route = pair.Preferred;
        session.Pin = route;
        session.Connect();

        session.Inputs.SprintStarted.Emit(Frame(1, 0));
        session.Inputs.SprintAttack.Emit(session.Now);
        Assert.True(session.Inputs.Dash.Timing.Active);
        Assert.Equal(FirstSteps(2), route.Matched);
        Frame(61, 1);
        Assert.Equal(FirstSteps(2), route.Matched);
        Frame(62, 1.21);
        Assert.Equal(0UL, route.Matched);
        session.Inputs.Dash.Performed.Emit(new(Frame(63, 1.22), airborne: false, grounded: true, downward: false,
            facingRight: true, binding: false, protection: false, cooldown: 0, reset: false));
        Assert.False(session.Inputs.Attack.Timing.Active);
        Assert.Equal(0, pair.History.Count);
    }

    [Fact]
    public void WallClingPublishesOneCompleteCardAtThePeak() {
        var cards = new System.Collections.Generic.List<Result>();
        session.Feedback += cards.Add;
        var cling = Track("wall-cling");
        var repress = Track("jump-repress");
        session.Connect();
        var wall = session.Walls;
        var presses = session.Presses;
        presses.Sample(Frame(1), Edge.Released, true, false, wall.TrackingCling);
        wall.Contact(Frame(2), true, true, toward: true);
        presses.Sample(session.Now, Edge.None, true, false, wall.TrackingCling);
        wall.Press(Frame(3));
        presses.Sample(session.Now, Edge.Pressed, true, false, wall.TrackingCling);
        wall.LaunchWall(session.Now, false, presses);
        Assert.Empty(cards);
        wall.WallTop(5.25f);
        var card = Assert.Single(cards);
        Assert.Same(cling, card.Technique);
        Assert.Equal(1, card.Measurements[1]?.Frames);
        Assert.Equal(5.25, card.Measurements[2]?.Value);
        Assert.Equal(1, repress.History.Count);
    }

    [Fact]
    public void NeutralPogoDistinguishesAnEarlyLandingFromALateJump() {
        var neutral = Track("neutral-pogo");
        session.Connect();
        var pogo = session.Thrusts;
        pogo.StartThrust(Frame(1, 0), new ThrustProfile(20, .2f, .02f), 0, true);
        pogo.LandThrust(Frame(6, .10), .10f, queued: true, idle: true);
        var next = Frame(7, .12);
        pogo.SampleThrust(next, .10f, false, true);
        pogo.JumpEligibility(next, true);
        session.Inputs.Jump.Performed.Emit(new(next, false, false));
        pogo.SettleThrust(next, false);

        var attempt = neutral.History[0];
        Assert.Equal(Verdict.Almost, attempt.Verdict);
        Assert.True(attempt.Measurements[0]?.Value < -40);
        Assert.Equal(0, attempt.Measurements[2]?.Frames);
    }

    [Fact]
    public void NeutralPogoConfirmsMeasuredAlignmentWithSpecificSuccessFeedback() {
        var neutral = Track("neutral-pogo");
        session.Connect();
        var thrust = session.Thrusts;
        thrust.StartThrust(Frame(1, 0), new ThrustProfile(20, .2f, .02f), 0, centered: true);
        thrust.EndThrust(Frame(23, .22), .22f);
        thrust.LandThrust(session.Now, .22f, queued: true, idle: true);
        var move = Frame(24, .23);
        thrust.SampleThrust(move, .22f, centered: false, queued: false);
        thrust.JumpEligibility(move, available: true);
        var jump = Frame(25, .24);
        session.Inputs.Jump.Performed.Emit(new(jump, false, false));
        thrust.SettleThrust(jump, interrupted: false);

        var result = neutral.History[0];
        Assert.Equal(Verdict.Good, result.Verdict);
        Assert.Equal("Pogo aligned", result.Message);
    }

    [Fact]
    public void CoyoteMissIsMeasuredFromTheLastGraceFrame() {
        var coyote = Track("coyote-jump");
        session.Connect();
        var edge = session.Edges;
        edge.LeaveEdge(Frame(2, .02), 0);
        edge.EdgeInput(Frame(4, .06), Edge.None, false, 1);
        edge.EdgeInput(Frame(6, .10), Edge.Pressed, false, 0);
        edge.SettleEdge(Frame(7, .12), false, false, false, false);
        var miss = coyote.History[0];
        Assert.Equal(Verdict.Missed, miss.Verdict);
        Assert.Equal(2, miss.Measurements[0]?.Frames);
    }

    [Fact]
    public void VaultFeedbackReportsClearanceAndObstacleSpecificCorrections() {
        var vault = Track("vault");
        session.Connect();

        session.Vaults.VaultApproach.Emit(Frame(1));
        session.Vaults.Vaulted.Emit(-.2f);
        var clearance = vault.History[0];
        Assert.Equal(Verdict.Almost, clearance.Verdict);
        Assert.Equal("Approach the ledge slightly higher.", clearance.Message);
        Assert.Equal(-.2, clearance.Measurements[0]?.Value ?? 0, 5);

        session.Vaults.VaultApproach.Emit(Frame(2));
        session.Vaults.VaultBlocked.Emit(new(Barrier.High, .3f));
        var obstacle = vault.History[1];
        Assert.Equal(Verdict.Missed, obstacle.Verdict);
        Assert.Equal("Approach lower to meet the ledge.", obstacle.Message);
        Assert.Equal(.3, obstacle.Measurements[0]?.Value ?? 0, 5);
    }
}
