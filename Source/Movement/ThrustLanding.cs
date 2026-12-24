using System;
using System.Collections.Generic;
using SpeedrunGym.Practice;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Movement;

internal sealed class ThrustLanding {
    private enum Phase { None, Takeoff, Dive, Recovery, Jumped }

    private Attempt<Phase> attempt;
    private ActionWindow jump;
    private Tick? ended, firstMove, movement;
    private float? thrustEnd;
    private float elapsed;
    private double? alignment;
    private Interval? jumpDelay;
    private bool neutral, buffered, pendingLanding;
    private bool? idleLanding;

    private readonly List<TechniqueState> readers = [];
    internal void Watch(TechniqueState move) => readers.Add(move);
    internal bool Enabled => readers.Exists(move => move.Active);
    internal float? Margin => (readers.Find(move => move.Pinned) ?? readers.Find(move => move.Tracked)
        ?? readers.Find(move => move.Timing.LandingMs.HasValue))?.Timing.LandingMs;
    internal event Action? Jumped, Started, Centered, Buffered, Landed, Cancelled;
    internal event Action<Interval?>? LostNeutral;
    internal event Action<double?, Interval?, Interval?, bool, bool>? Settled;
    internal bool Active => attempt.Active;
    internal bool TakingOff => attempt.Stage == Phase.Takeoff;
    internal bool Waiting => attempt.Stage == Phase.Recovery;
    internal bool Diving => attempt.Stage == Phase.Dive;
    internal bool CanLand => Diving || pendingLanding;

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
        Jumped?.Invoke();
    }

    internal void Begin(Tick now, in ThrustProfile profile, float timer, bool centered) {
        if (Active && !TakingOff) Reset();
        attempt.Enter(Phase.Dive, now);
        thrustEnd = profile.EndTime();
        Started?.Invoke();
        Observe(now, timer, centered, false);
    }

    internal void Observe(Tick now, float timer, bool centered, bool jumpQueued) {
        if (!Active || TakingOff) return;
        if (Diving) {
            if (!ended.HasValue) ReadThrust(timer);
            if (centered) {
                if (!neutral) Centered?.Invoke();
                neutral = true;
                movement = null;
            }
            ObserveBuffer(jumpQueued);
        }
        else {
            firstMove ??= now;
            if (Waiting) jump.ObserveQueue(now, jumpQueued);
        }
        if (!centered && neutral) movement ??= now;
    }

    private void ObserveBuffer(bool queued) {
        if (!queued || buffered) return;
        buffered = true;
        Buffered?.Invoke();
    }

    private void ReadThrust(float timer) {
        if (timer < elapsed || !float.IsFinite(timer)) thrustEnd = null;
        elapsed = timer;
    }

    internal void EndThrust(Tick now, float timer) {
        if (!CanLand || ended.HasValue) return;
        ReadThrust(timer);
        ended = now;
    }

    // Physics and animation can report the same landing in either order. Start timing
    // immediately so a buffered jump can launch before the last callback arrives.
    internal void Land(Tick now, float timer, bool queued, bool? idle) {
        if (!CanLand) return;
        if (idle.HasValue && idleLanding != true) idleLanding = idle;
        ObserveBuffer(queued);
        if (pendingLanding) {
            if (queued) jump.ObserveQueue(now, true);
            return;
        }
        if (!ended.HasValue) ReadThrust(timer);
        pendingLanding = true;
        if (movement?.Frame == now.Frame) firstMove = now;
        attempt.Enter(Phase.Recovery, now);
        jump.Begin(QueuedAction.Jump, now, new(false, queued), 350);
    }

    internal void ObserveJump(Tick now, bool eligible) {
        if (Waiting) jump.ObserveAvailability(now, eligible);
    }

    private bool ResolveLanding(Tick landed) {
        bool full = ended.HasValue && elapsed >= thrustEnd;
        if (!idleLanding.HasValue && !full) return false;
        if (!neutral || idleLanding == false || movement is { } press &&
            (press.Frame < landed.Frame || press.Frame == landed.Frame && idleLanding != true)) {
            LostNeutral?.Invoke(movement - landed);
            Reset();
            return false;
        }
        if (thrustEnd is { } end)
            alignment = full ? Math.Max(0, (landed - ended!.Value).Milliseconds)
                : -Math.Max(0, end - elapsed) * 1000;
        pendingLanding = false;
        Landed?.Invoke();
        return true;
    }

    internal void Settle(Tick now, bool interrupted) {
        if (!Active) return;
        if (interrupted || attempt.Expired(now, 1500)) {
            Reset();
            return;
        }
        if (jump.Start is not { } landed || pendingLanding && !ResolveLanding(landed)) return;
        bool complete = movement.HasValue && !Waiting;
        if (!complete && !jump.Expired(now)) return;
        var move = (movement - firstMove)?.NonNegative;
        Settled?.Invoke(alignment, move, jumpDelay, movement.HasValue, !Waiting);
        Reset();
    }

    internal void Reset() {
        if (Active) Cancelled?.Invoke();
        attempt.Reset();
        jump = default;
        ended = firstMove = movement = null;
        elapsed = 0;
        alignment = null;
        jumpDelay = null;
        idleLanding = null;
        neutral = buffered = pendingLanding = false;
    }
}
