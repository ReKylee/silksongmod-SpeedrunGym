using System;

namespace SpeedrunGym.Game;

internal sealed record SprintAttack(double Time, ulong InputTick) : GameAction(Time, InputTick) {
    // Recovery varies with the crest and whether the attack connects.
    internal static readonly TimeSpan RecoveryWindow = TimeSpan.FromMilliseconds(1000);
}

/// <summary>
/// <paramref name="AttackNumber"/> is the hero's counter after the swing.
/// <paramref name="CooldownSkipped"/> is the remaining cooldown bypassed by Sprint.
/// </summary>
internal sealed record Slash(double Time, ulong InputTick, Direction Direction, bool Airborne,
    int AttackNumber, TimeSpan CooldownSkipped, bool Downspike) : GameAction(Time, InputTick) {
    internal TimeSpan? Cooldown { get; init; }
    // A vertical swing still tells us whether Hornet turned after a dash.
    internal Direction Facing { get; init; } = Direction;
}

internal sealed record PogoHit(double Time, bool Protected) : GameEvent(Time);

internal sealed record Bind(double Time, ulong InputTick, bool Airborne) : GameAction(Time, InputTick);

internal sealed record Cast(double Time, ulong InputTick, Skill Skill, bool FullSpool) : GameAction(Time, InputTick);

internal sealed record SilkHit(double Time, bool FullSpool, bool SkillEquipped) : GameEvent(Time);

internal sealed record SpearWindup(double Time, bool Turning, bool HorizontalHeld, bool VerticalHeld) : InputEvent(Time) {
    internal bool Grounded { get; init; }
}

/// <summary>
/// Quick Cast chose an Up or Down tool slot, including an empty one, without starting Silkspear.
/// </summary>
internal sealed record VerticalToolInput(double Time) : GameEvent(Time);

internal sealed record SpearEnd(double Time) : GameEvent(Time);

internal sealed record SpearContact(double Time, SpearTarget Target) : GameEvent(Time);

internal enum SpearTarget {
    Enemy,
    Wall
}

internal enum Skill {
    Silkspear,
    ThreadStorm,
    Sharpdart,
    PaleNails,
    CrossStitch,
    RuneRage
}
