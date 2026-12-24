using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Gameplay;

internal readonly struct SprintRise(JumpRise rise, bool held, bool holding, bool broken, bool uncertain,
    Interval? delay, Interval? gap) {
    internal float Height => rise.Height;
    internal float Extra => Height - HeightReference.FullHeight;
    internal bool Low => Height < HeightReference.Full.Minimum;
    internal bool Gained => Height > HeightReference.Full.Maximum;
    internal bool Held => held;
    internal bool HeldThroughout => rise.Held;
    internal bool Holding => holding;
    internal bool Broken => broken;
    internal bool Uncertain => uncertain;
    internal Interval? Delay => delay;
    internal Interval? Gap => gap;
    internal bool Rejump => gap.HasValue;
}

internal sealed class SprintJumps {
    internal SprintJumps(PracticeInputs input) {
        input.WallJumped.Observe(_ => CancelDip());
        input.ScriptedJumped.Observe(_ => CancelDip());
    }

    internal Signal<Tick> DipDash { get; } = new();
    internal Signal<Tick> DipDashReleased { get; } = new();
    internal Signal<Tick> DipBuffered { get; } = new();
    internal Signal<Tick> DipReleased { get; } = new();
    internal Signal<Tick> DipCancelled { get; } = new();
    internal Signal<(bool Held, bool Buffered)> SprintLaunch { get; } = new();
    internal Signal<Tick> SprintCancelled { get; } = new();
    internal Signal<SprintRise> SprintPeak { get; } = new();
    internal Signal<SprintRise> DipPeak { get; } = new();
    internal Signal<SprintRise> HeldPeak { get; } = new();

    private enum DashPhase { None, Dash, Released, Buffered, Dip, Launch, Rising }

    private struct Sprint {
        internal DashPhase Phase;
        internal Tick Since;
        internal bool ReleasedDuringDip, ReleasedJump, Broken, Uncertain;
        internal JumpPress Repress;
    }

    private Sprint sprint;
    internal bool WatchesDip => DipPeak.Observed || HeldPeak.Observed || DipDash.Observed ||
        DipDashReleased.Observed || DipBuffered.Observed || DipReleased.Observed || DipCancelled.Observed;
    internal bool PreparingDip => sprint.Phase != DashPhase.None;
    internal bool MeasuringDip => sprint.Phase >= DashPhase.Dip;
    internal bool Rejump => sprint.Phase == DashPhase.Rising && sprint.Repress.Gap.HasValue;
    private bool Holding => MeasuringDip && !sprint.ReleasedJump;

    internal void BeginDash(Tick now) {
        CancelDip();
        sprint = new Sprint { Phase = DashPhase.Dash, Since = now };
        DipDash.Emit(now);
    }

    internal void DipInput(Tick now, Edge dash, JumpPress jump, bool groundDash) {
        if (MeasuringDip) {
            if (!now.Within(sprint.Since, 1500)) CancelDip();
            else if (jump.Edge == Edge.Released) DipJumpReleased(now);
            else if (sprint.ReleasedDuringDip && jump.Gap.HasValue && !sprint.Repress.Gap.HasValue)
                sprint.Repress = jump;
            return;
        }
        if (dash == Edge.Released && groundDash) {
            sprint = new Sprint { Phase = DashPhase.Released, Since = now };
            DipDashReleased.Emit(now);
        }
        if (sprint.Phase == DashPhase.None) return;
        if (!now.Within(sprint.Since, 400) || dash == Edge.Pressed || !groundDash && sprint.Phase != DashPhase.Buffered) {
            CancelDip();
            return;
        }
        if (jump.Edge == Edge.Pressed && groundDash && sprint.Phase == DashPhase.Released) {
            sprint.Phase = DashPhase.Buffered;
            DipBuffered.Emit(now);
        }
        if (jump.Edge == Edge.Released && sprint.Phase == DashPhase.Buffered) CancelDip();
    }

    internal bool DipStart(Tick now) {
        if (sprint.Phase != DashPhase.Buffered || !now.Within(sprint.Since, 400)) {
            CancelDip();
            return false;
        }
        sprint.Phase = DashPhase.Dip;
        sprint.Since = now;
        return true;
    }

    internal void DipExit(bool jumped) {
        if (sprint.Phase != DashPhase.Dip) return;
        if (jumped) sprint.Phase = DashPhase.Launch;
        else CancelDip();
    }

    internal void SprintTakeoff(Tick now, bool held) {
        if (MeasuringDip) {
            sprint.Phase = DashPhase.Rising;
            sprint.Since = now;
        }
        else CancelDip();
        SprintLaunch.Emit((held, Holding));
    }

    private void DipJumpReleased(Tick now) {
        sprint.ReleasedJump = true;
        if (sprint.Repress.Gap.HasValue) sprint.Broken = true;
        else {
            sprint.ReleasedDuringDip = sprint.Phase == DashPhase.Dip;
            if (sprint.ReleasedDuringDip) DipReleased.Emit(now);
        }
    }

    internal (SprintRise Peak, bool Reported) SprintTop(JumpRise rise, bool level, bool held) {
        var peak = new SprintRise(rise, held, Holding, sprint.Broken, sprint.Uncertain,
            sprint.Repress.Delay, sprint.Repress.Gap);
        if (level) SprintPeak.Emit(peak);
        bool reported = false;
        if (peak.Rejump) {
            reported = DipPeak.Tracked;
            DipPeak.Emit(peak);
        } else if (peak.Holding && held && peak.Gained) {
            reported = HeldPeak.Tracked;
            HeldPeak.Emit(peak);
        }
        CancelDip();
        return (peak, reported);
    }

    internal void CancelDip() {
        if (sprint.Phase == DashPhase.None) return;
        DipCancelled.Emit(sprint.Since);
        Reset();
    }

    internal void InputCleared() {
        if (sprint.Phase != DashPhase.None) sprint.Uncertain = true;
    }

    internal void Reset() => sprint = default;
}
