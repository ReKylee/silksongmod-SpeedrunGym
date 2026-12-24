namespace SpeedrunGym.Gameplay;

internal enum WallHeightMode { Off, WithTiming, EveryWallJump, LinesOnly }
internal enum StepJumpMode { Off, EveryJump, OnlyStepjump, WarnNonStepjump }
internal enum RulerSide { Behind, FacingSide, Left, Right }
internal enum RulerMode { Jump, Pogo, Wall, LinesOnly }

internal readonly struct RulerSnapshot(bool visible, bool right, bool pinned, bool showMeter, bool pogo,
    float? takeoff, HeightReference? target, float? peak, float? previous, float? cloak) {
    internal bool Visible { get; } = visible;
    internal bool Right { get; } = right;
    internal bool Pinned { get; } = pinned;
    internal bool ShowMeter { get; } = showMeter;
    internal bool Pogo { get; } = pogo;
    internal float? Takeoff { get; } = takeoff;
    internal HeightReference? Target { get; } = target;
    internal float? Peak { get; } = peak;
    internal float? Previous { get; } = previous;
    internal float? Cloak { get; } = cloak;
}

internal sealed class JumpRuler {
    private float? origin, previous, cloak, pendingCloak;
    private HeightReference? target;
    private bool right, pinned;
    private RulerMode mode;

    internal bool Active => origin.HasValue;
    internal bool WallMeter => mode == RulerMode.Wall;
    internal float? Peak { get; set; }

    internal RulerSnapshot Read(bool lines, bool compare) =>
        new(Active || lines, right, pinned, WallMeter, mode == RulerMode.Pogo, origin, target, Peak, compare ? previous : null, cloak);

    internal void Begin(float floor, bool facingRight, RulerSide side, HeightReference? reference,
        float? last, RulerMode mode = RulerMode.Jump) {
        if (!Active) Orient(facingRight, side);
        origin = floor;
        previous = last;
        target = reference;
        this.mode = mode;
        Peak = cloak = pendingCloak = null;
        pinned = false;
    }

    internal void Orient(bool facingRight, RulerSide side) {
        right = side switch {
            RulerSide.Behind => !facingRight,
            RulerSide.FacingSide => facingRight,
            _ => side == RulerSide.Right,
        };
    }

    internal void Press(float? foot) => pendingCloak = mode == RulerMode.LinesOnly ? null : foot - origin;

    internal void Observe(bool spiking, bool floating, bool doubleJumping) {
        pinned = spiking;
        if (doubleJumping) pendingCloak = null;
        if (floating && pendingCloak.HasValue) {
            cloak = pendingCloak;
            pendingCloak = null;
        }
    }

    internal void Hide() {
        origin = previous = Peak = cloak = pendingCloak = null;
        target = null;
        pinned = false;
        mode = default;
    }
}
