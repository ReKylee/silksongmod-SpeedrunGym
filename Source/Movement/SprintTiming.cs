using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Movement;

internal readonly struct SprintRise(JumpRise rise, bool level, bool held) {
    internal float Height => rise.Height;
    internal float Extra => Height - HeightReference.FullHeight;
    internal bool Gained => Height > HeightReference.Full.Maximum;
    internal bool Low => Height < HeightReference.Full.Minimum;
    internal bool Level => level;
    internal bool Held => held;
    internal bool HeldThroughout => rise.Held;
}

// Both dip variants use the same dash buffer, release frame and measured peak.
internal sealed class SprintTiming {
    private enum Phase { None, Anticipation, Launch, Rising }
    private Attempt<Phase> buffered;
    private StepBuffer buffer;
    private bool preparing, releasedInDip;
    private RepressWindow repress;

    internal bool ReadHeight, ReadHold, ReadRepress;
    internal event Action? Configuring;

    internal void Configure() {
        ReadHeight = ReadHold = ReadRepress = false;
        Configuring?.Invoke();
    }

    internal bool StepEnabled => ReadHold || ReadRepress;
    internal bool Tracking => buffered.Active;
    internal bool Anticipating => buffered.Stage == Phase.Anticipation;
    internal bool Rejump => buffered.Stage == Phase.Rising && releasedInDip && repress.Gap.HasValue;
    internal bool Holding => Tracking && !repress.Release.HasValue && !repress.Gap.HasValue && !Uncertain;
    internal bool Broken { get; private set; }
    internal bool Uncertain { get; private set; }
    internal Interval? Gap => repress.Gap;
    internal Interval? Delay => repress.Delay;
    internal bool Reported { get; set; }

    internal event Action? Dashed, Released, Buffered, JumpReleased, Cancelled;
    internal event Action<bool>? Launched;
    internal event Action<SprintRise>? Peaked;
    internal event Action<float>? HeightNotice;

    internal void GroundDash() {
        preparing = true;
        Dashed?.Invoke();
    }

    internal void Observe(Tick now, Edge dash, Edge jump, bool groundDash) {
        if (!Tracking) {
            bool released = buffer.Released;
            buffer.Observe(now, dash, jump, groundDash);
            if (!buffer.Released && (released || preparing && !groundDash)) Reset();
            else if (dash == Edge.Released && buffer.Released) Released?.Invoke();
            if (buffer.Buffered && jump == Edge.Pressed) Buffered?.Invoke();
            return;
        }
        if (buffered.Expired(now, 1500)) {
            Reset();
            return;
        }
        if (repress.Gap.HasValue) {
            Broken |= jump == Edge.Released;
            return;
        }
        if (jump == Edge.Released) {
            releasedInDip = Anticipating;
            JumpReleased?.Invoke();
        }
        repress.Observe(now, jump, 1500);
    }

    internal void Begin(Tick now) {
        if (buffer.Consume(now)) buffered.Enter(Phase.Anticipation, now);
        else Reset();
    }

    internal void ExitDip(Tick now, bool launched) {
        if (!Anticipating) return;
        if (launched) buffered.Enter(Phase.Launch, now);
        else Reset();
    }

    internal void Launch(Tick now, bool jumpHeld) {
        if (Tracking) buffered.Enter(Phase.Rising, now);
        else Reset();
        Launched?.Invoke(jumpHeld);
    }

    internal void InputCleared() {
        if (Tracking) Uncertain = true;
        else if (preparing || buffer.Released) Reset();
    }

    internal void Complete(in JumpRise rise, bool level, bool held, StepJumpMode mode) {
        var peak = new SprintRise(rise, level, held);
        Reported = false;
        Peaked?.Invoke(peak);
        if (!Reported && (Rejump || held && Holding) && (mode == StepJumpMode.EveryJump ||
            mode == (peak.Gained ? StepJumpMode.OnlyStepjump : StepJumpMode.WarnNonStepjump)))
            HeightNotice?.Invoke(peak.Extra);
        Reset();
    }

    internal void Reset() {
        Cancelled?.Invoke();
        buffer = default;
        buffered.Reset();
        repress.Reset();
        preparing = releasedInDip = Broken = Uncertain = false;
    }
}
