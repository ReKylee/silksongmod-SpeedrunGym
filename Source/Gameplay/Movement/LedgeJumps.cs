using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Gameplay;

internal sealed class LedgeJumps {
    internal LedgeJumps(PracticeInputs input, Signal<Tick> landed) {
        input.Dash.Performed.Observe(dash => {
            if (!dash.Grounded || !Observed) return;
            ledge = new Ledge { Dashing = true };
            EdgeDash.Emit(dash.Time);
        });
        input.Jump.Performed.Observe(jump => {
            if (ledge.Left is { } left && jump.Time.Within(left, 400)) EdgeJump.Emit(jump.Time - left);
            EndEdge(jump.Time);
        });
        landed.Observe(EndEdge);
        input.WallJumped.Observe(EndEdge);
        input.ScriptedJumped.Observe(EndEdge);
    }

    internal Signal<Tick> EdgeDash { get; } = new();
    internal Signal<Tick> EdgeBuffered { get; } = new();
    internal Signal<Tick> EdgeLost { get; } = new();
    internal Signal<Interval> EdgeJump { get; } = new();
    internal Signal<(bool Buffered, Interval? Late)> EdgeMiss { get; } = new();

    private struct Ledge {
        internal Tick? Press, Left, LastGrace;
        internal bool Dashing, Buffered;
    }

    private Ledge ledge;
    internal bool Observed => EdgeJump.Observed || EdgeMiss.Observed || EdgeDash.Observed ||
        EdgeBuffered.Observed || EdgeLost.Observed;
    internal bool NearEdge => ledge.Left.HasValue || ledge.Dashing;

    internal void LeaveEdge(Tick now, int grace) {
        if (ledge.Left.HasValue) return;
        ledge.Left = now;
        if (grace > 0) ledge.LastGrace = now;
        ledge.Buffered = ledge.Press.HasValue;
    }

    internal void EdgeInput(Tick now, Edge jump, bool dashing, int grace) {
        if (ledge.Left.HasValue) {
            if (jump == Edge.Pressed) ledge.Press ??= now;
            if (grace > 0) ledge.LastGrace = now;
        }
        else if (dashing && jump == Edge.Pressed) {
            ledge.Dashing = true;
            ledge.Press = now;
            EdgeBuffered.Emit(now);
        }
        else if (ledge.Dashing && (!dashing || jump == Edge.Released)) EndEdge(now);
    }

    internal void SettleEdge(Tick now, bool interrupted, bool cloakOrWings, bool grace, bool pending) {
        if (ledge.Left is not { } departure) return;
        if (interrupted || cloakOrWings && !ledge.Buffered || !now.Within(departure, 400)) {
            EndEdge(now);
            return;
        }
        if (grace || pending || ledge.Press is not { } press) return;
        var late = press - ledge.LastGrace;
        EdgeMiss.Emit((ledge.Buffered, late is { Frames: > 0 } ? late : null));
        EndEdge(now);
    }

    private void EndEdge(Tick now) {
        if (!NearEdge) return;
        EdgeLost.Emit(now);
        Reset();
    }

    internal void Reset() => ledge = default;
}
