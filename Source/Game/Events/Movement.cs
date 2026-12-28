using System;

namespace SpeedrunGym.Game;

internal sealed record Jump(double Time, ulong InputTick, bool UsedLedgeGrace, bool Sprinting, float Height)
    : GameAction(Time, InputTick) {
    internal TimeSpan? TimeOffLedge { get; init; }
    internal float RisePerTick { get; init; }
}

internal sealed record DoubleJump(double Time, ulong InputTick) : GameAction(Time, InputTick);

internal sealed record WallJump(double Time, ulong InputTick, bool Queued, bool FromSlide)
    : GameAction(Time, InputTick) {
    internal bool ContactJump { get; init; }
    internal InputSample? QueuedAt { get; init; }
    internal InputSample? SlideStarted { get; init; }
    internal ButtonChange? Repress { get; init; }
}

internal sealed record WallJumpBlocked(double Time, bool DashingDown, bool HorizontalHeld) : GameEvent(Time) {
    internal bool NonSlider { get; init; }
    internal bool TooShort { get; init; }
    internal TimeSpan? OutsideReach { get; init; }
    internal float? Distance { get; init; }
}

/// <summary>
/// Negative alignment means the floor interrupted a downspike. Positive means it ended above the floor.
/// </summary>
internal sealed record Landing(double Time, bool Neutral, TimeSpan? Alignment = null) : GameEvent(Time) {
    /// <summary>
    /// The game applies another thrust tick at equality. Advance the same float timer
    /// from <paramref name="elapsed"/> at contact, or from zero for the height guide.
    /// </summary>
    internal static float? FullThrustTime(float duration, float step, float elapsed = 0) {
        if (!(duration > 0 && step > 0 && duration / step <= 4096 && elapsed >= 0) ||
            !float.IsFinite(step) || !float.IsFinite(elapsed)) return null;
        while (elapsed <= duration) elapsed += step;
        return elapsed;
    }
}

internal sealed record Apex(double Time, float Height, ulong? LastJumpRelease = null) : GameEvent(Time) {
    internal float RiseFrom(Jump launch) => Math.Max(0, Height - launch.Height);
}

internal sealed record Sprint(double Time) : InputEvent(Time);

internal enum VaultExit { Landed, Stalled, Unmeasured, Mantled, ClamberBlocked, Conveyor }

internal sealed record Vault(double Time, VaultExit Exit, float? Clearance = null) : GameEvent(Time);

internal sealed record Float(double Time, ulong InputTick) : GameAction(Time, InputTick);

internal sealed record Dash(double Time, ulong InputTick, Direction Direction, bool Airborne, bool Binding, bool Protected)
    : GameAction(Time, InputTick) {
    internal TimeSpan? CooldownBefore { get; init; }
}

internal sealed record DownDashEnd(double Time, bool Glided) : GameEvent(Time);

internal sealed record Clawline(double Time, ulong InputTick) : GameAction(Time, InputTick) {
    // Travel to the target can take longer than a normal input transition.
    internal static readonly TimeSpan TravelWindow = TimeSpan.FromMilliseconds(800);
}

internal sealed record ClawlineHit(double Time, bool Protected) : GameEvent(Time);

internal sealed record RoomExit(double Time) : GameEvent(Time);

/// <summary>
/// Control returned after entering through a side gate. The room can finish loading earlier.
/// </summary>
internal sealed record RoomEntry(double Time, double EnteredAt) : GameEvent(Time);

internal sealed record Brew(double Time, ulong InputTick) : GameAction(Time, InputTick);

internal sealed record BrewBurst(double Time) : GameEvent(Time);

internal sealed record BrewEnd(double Time) : GameEvent(Time);
