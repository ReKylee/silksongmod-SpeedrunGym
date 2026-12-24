using Xunit;
using SpeedrunGym.Attempts;
using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Tests;

public sealed class PracticeTests {
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TripleHitWaitsForBothMiddleActions(bool jumpFirst) {
        var session = new PracticeSession(default);
        session[Technique.TripleHit].Configure(true);
        session[Technique.DashSlashReset].Configure(true);
        session.Progress.Select(Technique.TripleHit.Inputs[0]);
        var sequence = session.Cancels;

        Tick Frame(int frame) {
            var now = new Tick(frame, frame * .01);
            session.Progress.BeginFrame(now, 1);
            return now;
        }

        sequence.OnSprintAttack(Frame(1));
        sequence.OnRelease();
        sequence.OnDash(new(Frame(2), airborne: false, downward: false, facingRight: true,
            grounded: true, airDash: false, cooldown: 0, attackQueued: false));
        sequence.Observe(new(Frame(3), QueuedAction.Attack, new ActionSample(true, false)));
        if (jumpFirst) sequence.OnJump(Frame(4));
        sequence.OnSwing(new(Frame(5), Swing.Side, jumpFirst, true, .2f));
        if (!jumpFirst) sequence.OnJump(Frame(6));
        Assert.Equal(Mark.Sprint | Mark.SprintAttack | Mark.ReleaseDash | Mark.CancelDash | Mark.MiddlePair, session.Progress.Matched);

        sequence.OnDash(new(Frame(7), airborne: true, downward: false, facingRight: true,
            grounded: false, airDash: true, cooldown: 0, attackQueued: true));
        sequence.Observe(new(Frame(8), QueuedAction.Attack, new ActionSample(true, true)));
        sequence.OnSwing(new(Frame(8), Swing.Side, true, true, .2f));
        Assert.Equal(session.Progress.Selected!.Checkpoints, session.Progress.Matched);
        Assert.Equal(0, session[Technique.DashSlashReset].History.Count);
        var result = session[Technique.TripleHit].History[0];
        Assert.Equal(Verdict.Good, result.Verdict);
        Assert.Equal(2, result.Measurements[0]?.Frames);
        Assert.Equal(0, result.Measurements[1]?.Frames);
    }

    [Fact]
    public void APracticePinCanExpireWithoutRecordingAnAttempt() {
        var session = new PracticeSession(default);
        session.Progress.Select(Technique.DashSlashReset.Inputs[0]);
        var move = session.Cancels;
        move.OnSprintAttack(new(1, 0));
        Assert.True(move.Enabled);
        Assert.Equal(Mark.Sprint | Mark.SprintAttack, session.Progress.Matched);
        session.Progress.BeginFrame(new(61, 1), 0);
        move.Expire(new(61, 1));
        Assert.Equal(Mark.Sprint | Mark.SprintAttack, session.Progress.Matched);
        move.Expire(new(62, 1.21));
        Assert.Equal(Mark.None, session.Progress.Matched);
        Assert.False(move.OnDash(new(new(63, 1.22), false, false, true, true, false, 0, false)));
        Assert.Equal(0, session[Technique.DashSlashReset].History.Count);
    }

    [Fact]
    public void WallClingPublishesOneCompleteCardAtThePeak() {
        var session = new PracticeSession(default);
        session[Technique.WallCling].Configure(true);
        session[Technique.JumpRepress].Configure(true);
        var wall = session.Walls;
        wall.BeforeJump(new(1, .01), Edge.Released, false, false, false, false);
        wall.ObserveContact(new(2, .02), true, true, toward: true);
        wall.BeforeJump(new(2, .02), Edge.None, false, false, false, false);
        wall.BeforeJump(new(3, .03), Edge.Pressed, false, false, false, false);
        wall.Launch(new(3, .03), false);
        Assert.False(session.TryRead(out _));
        wall.Peak(5.25f);
        Assert.True(session.TryRead(out var card));
        Assert.False(session.TryRead(out _));
        Assert.Equal(Technique.WallCling, card.Technique);
        Assert.Equal(1, card.Measurements[1]?.Frames);
        Assert.Equal(5.25, card.Measurements[2]?.Value);
        Assert.Equal(1, session[Technique.JumpRepress].History.Count);
    }

    [Fact]
    public void NeutralPogoDistinguishesAnEarlyLandingFromALateJump() {
        var session = new PracticeSession(default);
        session[Technique.NeutralPogo].Configure(true);
        var pogo = session.Jumps.Neutral;
        pogo.Begin(new(1, 0), new ThrustProfile(20, .2f, .02f), 0, true);
        pogo.Land(new(6, .10), .10f, queued: true, idle: true);
        var next = new Tick(7, .12);
        pogo.Observe(next, .10f, false, true);
        pogo.ObserveJump(next, true);
        pogo.Launch(next);
        pogo.Settle(next, false);

        var attempt = session[Technique.NeutralPogo].History[0];
        Assert.Equal(Verdict.Almost, attempt.Verdict);
        Assert.True(attempt.Measurements[0]?.Value < -40);
        Assert.Equal(0, attempt.Measurements[2]?.Frames);
    }

    [Fact]
    public void CoyoteMissIsMeasuredFromTheLastGraceFrame() {
        var session = new PracticeSession(default);
        session[Technique.CoyoteJump].Configure(true);
        var move = session.Jumps.Ledge;
        move.ObserveFloor(new(1, 0), true, false);
        move.ObserveFloor(new(2, .02), false, false);
        move.ObserveInput(new(4, .06), Edge.None, false, 1);
        move.ObserveInput(new(6, .10), Edge.Pressed, false, 0);
        move.Settle(new(7, .12), false, false, false, false);
        var miss = session[Technique.CoyoteJump].History[0];
        Assert.Equal(Verdict.Missed, miss.Verdict);
        Assert.Equal(2, miss.Measurements[0]?.Frames);
    }
}
