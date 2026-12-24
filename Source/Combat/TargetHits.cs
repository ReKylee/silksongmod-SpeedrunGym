using System;
using System.Collections.Generic;

namespace SpeedrunGym.Combat;

[Flags]
internal enum Strike {
    None = 0,
    Needle = 1,
    Pogo = 2,
    Circlet = 4,
    Left = 8,
    Right = 16
}

internal sealed class TargetHits {
    private readonly Dictionary<int, Strike> targets = new();

    internal bool Blocked { get; private set; }
    internal int CircletDamage { get; private set; }
    internal bool PogoDamage { get; private set; }

    internal void Record(int target, Strike strike, int damage) {
        if (damage <= 0) {
            Blocked = true;
            return;
        }

        if ((strike & (Strike.Left | Strike.Right)) != 0) strike |= Strike.Circlet;
        if ((strike & Strike.Circlet) != 0) CircletDamage += damage;
        if (strike == Strike.Pogo) PogoDamage = true;
        targets.TryGetValue(target, out var previous);
        targets[target] = previous | strike;
    }

    internal bool SameTarget(Strike required) {
        foreach (var hits in targets.Values)
            if ((hits & required) == required) return true;
        return false;
    }

    internal void Clear() {
        targets.Clear();
        Blocked = PogoDamage = false;
        CircletDamage = 0;
    }
}
