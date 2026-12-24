using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Gameplay;

internal sealed class ThrustLandings {
    internal ThrustLandings(PracticeInputs input) {
        input.Jump.Performed.Observe(jump => LaunchJump(jump.Time));
        input.ScriptedJumped.Observe(LaunchJump);
        input.WallJumped.Observe(CancelThrust);
    }

    internal Signal<Tick> ThrustStarted { get; } = new();
    internal Signal<Tick> Centered { get; } = new();
    internal Signal<Tick> ThrustBuffered { get; } = new();
    internal Signal<Tick> ThrustLanded { get; } = new();
    internal Signal<Tick> ThrustCancelled { get; } = new();
    internal Signal<Interval?> LostNeutral { get; } = new();
    internal Signal<(double? Alignment, Interval? Direction, Interval? Jump, bool Moved, bool Launched)> ThrustFollowUp { get; } = new();

    private struct Dive {
        internal Tick? Started, Ended, FirstMove, Moved;
        internal float? ExpectedEnd;
        internal float Elapsed;
        internal bool Neutral, Buffered, Launched;
        internal ActionWindow Jump;
        internal Interval? JumpDelay;
        internal readonly bool Waiting => Jump.Active && !Launched;

        internal void ReadTimer(float timer) {
            if (!float.IsFinite(timer) || timer < Elapsed) ExpectedEnd = null;
            Elapsed = timer;
        }
    }

    private Dive thrust;
    internal bool Armed { get; set; }
    internal bool Observed => ThrustStarted.Observed || Centered.Observed || ThrustBuffered.Observed ||
        ThrustLanded.Observed || ThrustFollowUp.Observed || LostNeutral.Observed || ThrustCancelled.Observed;
    internal bool Active => thrust.Started.HasValue;
    internal bool NeedsJumpEligibility(Tick now) => thrust.Waiting && !thrust.Jump.Delay(now).HasValue;

    internal void StartThrust(Tick now, ThrustProfile profile, float timer, bool centered) {
        CancelThrust(now);
        thrust = new Dive { Started = now, ExpectedEnd = profile.EndTime() };
        ThrustStarted.Emit(now);
        SampleThrust(now, timer, centered, false);
    }

    internal void SampleThrust(Tick now, float timer, bool centered, bool queued) {
        if (thrust.Jump.Active) {
            thrust.FirstMove ??= now;
            if (thrust.Waiting) thrust.Jump.ObserveQueue(now, queued);
        }
        else {
            if (!thrust.Ended.HasValue) thrust.ReadTimer(timer);
            if (centered) {
                if (!thrust.Neutral) Centered.Emit(now);
                thrust.Neutral = true;
                thrust.Moved = null;
            }
            if (queued) BufferThrust(now);
        }
        if (!centered && thrust.Neutral) thrust.Moved ??= now;
    }

    private void BufferThrust(Tick now) {
        if (thrust.Buffered) return;
        thrust.Buffered = true;
        ThrustBuffered.Emit(now);
    }

    internal void EndThrust(Tick now, float timer) {
        if (!Active || thrust.Ended.HasValue || thrust.Jump.Active) return;
        thrust.ReadTimer(timer);
        thrust.Ended = now;
    }

    internal void LandThrust(Tick now, float timer, bool queued, bool? idle) {
        if (!Active || thrust.Jump.Active) return;
        if (!thrust.Ended.HasValue) thrust.ReadTimer(timer);
        if (queued) BufferThrust(now);
        if (!thrust.Neutral || idle == false || thrust.Moved is { } moved && (moved.Frame < now.Frame || idle != true)) {
            LostNeutral.Emit(thrust.Moved - now);
            CancelThrust(now);
            return;
        }
        if (thrust.Moved.HasValue) thrust.FirstMove = now;
        thrust.Jump.Begin(now, new(false, queued), 350);
        ThrustLanded.Emit(now);
    }

    internal void JumpEligibility(Tick now, bool available) {
        if (!thrust.Waiting) return;
        thrust.Jump.ObserveAvailability(now, available);
    }

    private void LaunchJump(Tick now) {
        if (!thrust.Waiting) return;
        thrust.Launched = true;
        thrust.JumpDelay = thrust.Jump.Delay(now);
    }

    internal void SettleThrust(Tick now, bool interrupted) {
        if (interrupted || !now.Within(thrust.Started, 1500)) {
            CancelThrust(now);
            return;
        }
        if (thrust.Jump.Start is not { } landing) return;
        if ((!thrust.Moved.HasValue || !thrust.Launched) && !thrust.Jump.Expired(now)) return;
        double? alignment = null;
        if (thrust.ExpectedEnd is { } end) {
            alignment = thrust.Ended is { } ended && thrust.Elapsed >= end
                ? Math.Max(0, (landing - ended).Milliseconds)
                : -Math.Max(0, end - thrust.Elapsed) * 1000;
        }
        var direction = (thrust.Moved - thrust.FirstMove)?.NonNegative;
        ThrustFollowUp.Emit((alignment, direction, thrust.JumpDelay, thrust.Moved.HasValue, thrust.Launched));
        CancelThrust(now);
    }

    private void CancelThrust(Tick now) {
        if (Active) ThrustCancelled.Emit(now);
        Reset();
    }

    internal void Reset() {
        Armed = false;
        thrust = default;
    }
}
