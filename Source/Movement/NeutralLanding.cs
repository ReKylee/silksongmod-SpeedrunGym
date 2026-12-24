using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

internal sealed class NeutralLanding(PracticeSession session) {
    private const Technique Key = Technique.NeutralPogo;
    private enum Phase { None, Dive, Recovery, Jumped }

    private Attempt<Phase> attempt;
    private ActionWindow jump;
    private Tick? landed, ended, firstMove, movement;
    private float? thrustEnd;
    private float elapsed;
    private double? alignment;
    private Interval? jumpDelay;
    private bool neutral, buffered;

    internal bool Active => attempt.Active;
    internal bool Waiting => attempt.Stage == Phase.Recovery;
    internal bool Diving => attempt.Stage == Phase.Dive;

    internal void Begin(Tick now, in ThrustProfile profile, float timer, bool centered) {
        Reset();
        attempt.Begin(Phase.Dive, now);
        thrustEnd = profile.EndTime();
        session.Confirm(Key, Mark.DownAttack);
        Observe(now, timer, centered, false);
    }

    internal void Observe(Tick now, float timer, bool centered, bool jumpQueued) {
        if (!Active) return;
        if (Diving && !ended.HasValue) ReadThrust(timer);
        if (!Diving) firstMove ??= now;
        if (centered) {
            if (!neutral && Diving) session.Confirm(Key, Mark.ReleaseMove);
            neutral = true;
            if (Diving) movement = null;
        }
        else if (neutral) movement ??= now;
        if (Diving) ObserveBuffer(jumpQueued);
        if (Waiting) jump.ObserveQueue(now, jumpQueued);
    }

    private void ObserveBuffer(bool queued) {
        if (!queued || buffered) return;
        buffered = true;
        session.Confirm(Key, Mark.Buffer);
    }

    private void ReadThrust(float timer) {
        if (timer < elapsed || !float.IsFinite(timer)) thrustEnd = null;
        elapsed = timer;
    }

    internal void EndThrust(Tick now, float timer) {
        if (!Diving || ended.HasValue) return;
        ReadThrust(timer);
        ended = now;
    }

    // Idle confirms neutral. Full thrust can also end above the floor without a recovery animation.
    internal void Land(Tick now, float timer, bool queued, bool? idle) {
        if (!Diving) return;
        if (!ended.HasValue) ReadThrust(timer);
        landed ??= now;
        bool full = ended.HasValue && elapsed >= thrustEnd;
        if (!alignment.HasValue && thrustEnd is { } end)
            alignment = full ? Math.Max(0, (landed.Value - ended!.Value).Milliseconds)
                : -Math.Max(0, end - elapsed) * 1000;

        if (idle == false) {
            var early = movement is { } moved ? Measure.Time(Metric.Direction, moved - now) : null;
            session.Report(Key, Verdict.Missed, early.HasValue
                ? "Wait for the landing before moving." : "Release movement before landing.", new(early));
            Reset();
            return;
        }
        if (idle != true && !full) return;
        attempt.Advance(Phase.Recovery, now);
        if (!neutral && idle == true) session.Confirm(Key, Mark.ReleaseMove);
        ObserveBuffer(queued);
        session.Confirm(Key, Mark.Landing);
        neutral = true;
        if (movement?.Seconds < now.Seconds) movement = null;
        jump.Begin(now, queued: queued);
    }

    internal void ObserveJump(Tick now, bool eligible) {
        if (Waiting) jump.ObserveAvailability(now, eligible);
    }

    internal void Launch(Tick now) {
        if (!Waiting) return;
        jumpDelay = jump.Delay(now);
        attempt.Advance(Phase.Jumped, now);
    }

    internal void Settle(Tick now, bool interrupted) {
        if (!Active) return;
        if (interrupted || Diving && attempt.Expired(now, 1500)) {
            Reset();
            return;
        }
        if (Diving || !landed.HasValue) return;
        bool complete = movement.HasValue && !Waiting;
        if (!complete && now.Within(landed, 350)) return;
        Interval? move = movement is { } press && firstMove is { } ready ? (press - ready).NonNegative : null;
        var evidence = new Measurements(alignment is { } ms ? new Measure(Metric.HeightAlignment, ms) : null,
            Measure.Time(Metric.Direction, move), Measure.Time(Metric.Jump, jumpDelay));
        if (complete) session.Confirm(Key, Mark.Finish);
        var (verdict, cue) = Evaluate(move);
        session.Report(Key, verdict, cue, evidence);
        Reset();
    }

    private (Verdict, string) Evaluate(Interval? move) {
        if (!movement.HasValue) return (Verdict.Almost, "Move again after landing.");
        if (Waiting) return (Verdict.Almost, "Buffer Jump just before landing.");
        if (alignment is { } offset && !Interval.WithinMargin(offset, session.LandingMargin))
            return (Verdict.Almost, offset < 0 ? "Start the pogo higher." : "Start the pogo lower.");
        if (!alignment.HasValue || move is not { } direction || jumpDelay is not { } jumpTime)
            return (Verdict.Observed, "Pogo landing and follow-up confirmed");
        bool moveLast = direction.Milliseconds > jumpTime.Milliseconds;
        var grade = session.Grade(Key, moveLast ? direction : jumpTime);
        if (grade == Verdict.Good) return (grade, "Pogo aligned");
        return (grade, moveLast ? "Move sooner after landing." : "Buffer Jump just before landing.");
    }

    internal void Reset() {
        if (Active) session.Cancel(Key);
        attempt.Reset();
        jump = default;
        landed = ended = firstMove = movement = null;
        elapsed = 0;
        alignment = null;
        jumpDelay = null;
        neutral = buffered = false;
    }
}
