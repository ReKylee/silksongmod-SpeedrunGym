using System;
using System.Collections.Generic;

namespace SpeedrunGym.Game;

internal sealed record Circlet(double Time, bool DoubleJump) : GameEvent(Time);

[Flags]
internal enum Strike {
    None = 0,
    Circlet = 1 << 0,
    Left = 1 << 1,
    Right = 1 << 2,
    Needle = 1 << 3,
    Pogo = 1 << 4
}

/// <summary>
/// Each target collects only strikes that reduced its health during this activation.
/// </summary>
internal sealed record CircletEnd(double Time, Circlet Start, bool Turned, IReadOnlyDictionary<int, Strike> Targets,
    bool? SupportsTurnaround = null, int? Damage = null, Strike Blocked = Strike.None,
    Slash? Swing = null, CircletEnd? BlockedRetry = null)
    : GameEvent(Time) {
    internal bool Connected => HitSameTarget(Strike.Circlet);

    internal bool WasBlocked(Strike attack) => (Blocked & attack) != 0;

    internal bool HitSameTarget(Strike required) {
        foreach (var hits in Targets.Values)
            if ((hits & required) == required) return true;
        return false;
    }
}
