using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

internal sealed class NeutralLanding(PracticeSession session) {
    private const Technique Key = Technique.NeutralPogo;
    private enum Phase { None, Takeoff, Dive, Recovery, Jumped }

    private Attempt<Phase> attempt;
    private ActionWindow jump;
    private Tick? landed, ended, firstMove, movement;
    private float? thrustEnd;
    private float elapsed;
    private double? alignment;
    private Interval? jumpDelay;
    private bool neutral, buffered;

    internal bool Active => attempt.Active;
    internal bool TakingOff => attempt.Stage == Phase.Takeoff;
    internal bool Waiting => attempt.Stage == Phase.Recovery;
    internal bool Diving => attempt.Stage == Phase.Dive;

    internal void Launch(Tick now, bool canPogo = false) {
        if (Waiting) {
            jumpDelay = jump.Delay(now);
            attempt.Enter(Phase.Jumped, now);
            return;
        }
        if (attempt.Stage == Phase.Jumped) return;
        if (Active) Reset();
        if (!canPogo) return;
        attempt.Enter(Phase.Takeoff, now);
        session.Progress.Confirm(Key, Mark.Jump);
    }

    internal void Begin(Tick now, in ThrustProfile profile, float timer, bool centered) {
        if (Active && !TakingOff) Reset();
        attempt.Enter(Phase.Dive, now);
        thrustEnd = profile.EndTime();
        session.Progress.Confirm(Key, Mark.DownAttack);
        Observe(now, timer, centered, false);
    }

    internal void Observe(Tick now, float timer, bool centered, bool jumpQueued) {
        if (!Active || TakingOff) return;
        if (Diving && !ended.HasValue) ReadThrust(timer);
        if (!Diving) firstMove ??= now;
        if (centered) {
            if (!neutral && Diving) session.Progress.Confirm(Key, Mark.ReleaseMove);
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
        session.Progress.Confirm(Key, Mark.Buffer);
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

    // A full thrust can skip the landing animation. Neither path proves a direction was released.
    internal void Land(Tick now, float timer, bool queued, bool? idle) {
        if (!Diving) return;
        if (!ended.HasValue) ReadThrust(timer);
        landed ??= now;
        bool full = ended.HasValue && elapsed >= thrustEnd;
        if (!alignment.HasValue && thrustEnd is { } end)
            alignment = full ? Math.Max(0, (landed.Value - ended!.Value).Milliseconds)
                : -Math.Max(0, end - elapsed) * 1000;

        if (!idle.HasValue && !full) return;
        if (!neutral || idle == false || movement is { } press && (idle != true || press.Frame < now.Frame)) {
            var early = movement is { } moved ? Measure.Time(Metric.Direction, moved - now) : null;
            session.Report(Key, Verdict.Missed, early.HasValue
                ? "Wait for the landing before moving." : "Release movement before landing.", new(early));
            Reset();
            return;
        }
        attempt.Enter(Phase.Recovery, now);
        ObserveBuffer(queued);
        session.Progress.Confirm(Key, Mark.Landing);
        jump.Begin(Control.Jump, now, new(false, queued));
    }

    internal void ObserveJump(Tick now, bool eligible) {
        if (Waiting) jump.ObserveAvailability(now, eligible);
    }

    internal void Settle(Tick now, bool interrupted) {
        if (!Active) return;
        if (interrupted || (Diving || TakingOff) && attempt.Expired(now, 1500)) {
            Reset();
            return;
        }
        if (Diving || !landed.HasValue) return;
        bool complete = movement.HasValue && !Waiting;
        if (!complete && now.Within(landed, 350)) return;
        Interval? move = movement is { } press && firstMove is { } ready ? (press - ready).NonNegative : null;
        var evidence = new Measurements(alignment is { } ms ? new Measure(Metric.HeightAlignment, ms) : null,
            Measure.Time(Metric.Direction, move), Measure.Time(Metric.Jump, jumpDelay));
        if (complete) {
            session.Progress.Confirm(Key, Mark.Finish);
            session.Report(Key, "Pogo landing and follow-up confirmed", evidence);
        }
        else session.Report(Key, Verdict.Almost, movement.HasValue
            ? "Buffer Jump just before landing." : "Move again after landing.", evidence);
        Reset();
    }

    internal void Reset() {
        if (Active) session.Progress.Cancel(Key);
        attempt.Reset();
        jump = default;
        landed = ended = firstMove = movement = null;
        elapsed = 0;
        alignment = null;
        jumpDelay = null;
        neutral = buffered = false;
    }
}
