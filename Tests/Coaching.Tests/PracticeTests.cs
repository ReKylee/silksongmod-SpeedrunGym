using System.Collections.Generic;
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
        session.Options.Select(Technique.TripleHit, true);
        session.Options.Select(Technique.DashSlashReset, true);
        session.Progress.Select(Catalog.Get(Technique.TripleHit).Inputs[0]);
        var sequence = new DashCancels(session);

        Tick Frame(int frame) {
            var now = new Tick(frame, frame * .01);
            session.Progress.BeginFrame(now, 1);
            return now;
        }

        sequence.OnSprintAttack(Frame(1));
        sequence.OnRelease();
        sequence.OnDash(new(Frame(2), false, false, true, true, false, 0, false));
        sequence.Observe(new(Frame(3), Control.Attack, new ActionSample(true, false)));
        if (jumpFirst) sequence.OnJump(Frame(4));
        sequence.OnSwing(new(Frame(5), Swing.Side, jumpFirst, true, .2f));
        if (!jumpFirst) sequence.OnJump(Frame(6));
        Assert.Equal(Mark.Sprint | Mark.SprintAttack | Mark.ReleaseDash | Mark.CancelDash | Mark.MiddlePair, session.Progress.Matched);

        sequence.OnDash(new(Frame(7), true, false, true, false, true, 0, true));
        sequence.Observe(new(Frame(8), Control.Attack));
        sequence.OnSwing(new(Frame(8), Swing.Side, true, true, .2f));
        Assert.Equal(session.Progress.Selected!.Checkpoints, session.Progress.Matched);
        Assert.Equal(0, session[Technique.DashSlashReset].Count);
        var result = session[Technique.TripleHit][0];
        Assert.Equal(Verdict.Good, result.Verdict);
        Assert.Equal(2, result.Measurements[0]?.Frames);
        Assert.Equal(0, result.Measurements[1]?.Frames);
    }

    [Fact]
    public void APracticePinCanExpireWithoutRecordingAnAttempt() {
        var session = new PracticeSession(default);
        session.Progress.Select(Catalog.Get(Technique.DashSlashReset).Inputs[0]);
        var move = new DashCancels(session);
        move.OnSprintAttack(new(1, 0));
        Assert.True(move.Enabled);
        Assert.Equal(Mark.Sprint | Mark.SprintAttack, session.Progress.Matched);
        session.Progress.BeginFrame(new(61, 1), 0);
        move.Expire(new(61, 1));
        Assert.Equal(Mark.Sprint | Mark.SprintAttack, session.Progress.Matched);
        move.Expire(new(62, 1.21));
        Assert.Equal(Mark.None, session.Progress.Matched);
        Assert.False(move.OnDash(new(new(63, 1.22), false, false, true, true, false, 0, false)));
        Assert.Equal(0, session[Technique.DashSlashReset].Count);
    }

    [Fact]
    public void WallClingPublishesOneCompleteCardAtThePeak() {
        var cards = new List<Result>();
        var session = new PracticeSession(default);
        session.Options.Select(Technique.WallCling, true);
        session.Options.Select(Technique.JumpRepress, true);
        session.ResultReady += cards.Add;
        var wall = new WallTiming(session);
        wall.BeforeJump(new(1, .01), Edge.Released, false, false, false, false);
        wall.ObserveContact(new(2, .02), true, true, toward: true);
        wall.BeforeJump(new(2, .02), Edge.None, false, false, false, false);
        wall.BeforeJump(new(3, .03), Edge.Pressed, false, false, false, false);
        wall.Launch(new(3, .03), false);
        Assert.Empty(cards);
        wall.Peak(5.25f);
        var card = Assert.Single(cards);
        Assert.Equal(Technique.WallCling, card.Technique);
        Assert.Equal(1, card.Measurements[1]?.Frames);
        Assert.Equal(5.25, card.Measurements[2]?.Value);
        Assert.Equal(1, session[Technique.JumpRepress].Count);
    }

    [Fact]
    public void NeutralPogoDistinguishesAnEarlyLandingFromALateJump() {
        var session = new PracticeSession(default);
        session.Options.Select(Technique.NeutralPogo, true);
        var pogo = new NeutralLanding(session);
        pogo.Begin(new(1, 0), new ThrustProfile(20, .2f, .02f), 0, true);
        pogo.Land(new(6, .10), .10f, queued: true, idle: true);
        var next = new Tick(7, .12);
        pogo.Observe(next, .10f, false, true);
        pogo.ObserveJump(next, true);
        pogo.Launch(next);
        pogo.Settle(next, false);

        var attempt = session[Technique.NeutralPogo][0];
        Assert.Equal(Verdict.Almost, attempt.Verdict);
        Assert.True(attempt.Measurements[0]?.Value < -40);
        Assert.Equal(0, attempt.Measurements[2]?.Frames);
    }

    [Fact]
    public void CoyoteMissIsMeasuredFromTheLastGraceFrame() {
        var session = new PracticeSession(default);
        session.Options.Select(Technique.CoyoteJump, true);
        var move = new LedgeJump(session);
        move.ObserveFloor(new(1, 0), true, false);
        move.ObserveFloor(new(2, .02), false, false);
        move.ObserveInput(new(4, .06), Edge.None, false, 1);
        move.ObserveInput(new(6, .10), Edge.Pressed, false, 0);
        move.Settle(new(7, .12), false, false, false, false);
        var miss = session[Technique.CoyoteJump][0];
        Assert.Equal(Verdict.Missed, miss.Verdict);
        Assert.Equal(2, miss.Measurements[0]?.Frames);
    }
}
