using System;
using System.Collections.Generic;

namespace SpeedrunGym.Gameplay;

[Flags]
internal enum Strike { None = 0, Needle = 1, Pogo = 2, Circlet = 4, Left = 8, Right = 16 }

internal sealed class TargetHits {
    private readonly Dictionary<int, Strike> damage = new();

    internal int CircletDamage { get; private set; }
    internal bool PogoDamage { get; private set; }
    internal bool Blocked { get; private set; }
    internal uint Combinations { get; private set; }

    internal void Record(int target, Strike strike, int amount) {
        if (amount <= 0) {
            Blocked = true;
            return;
        }
        if ((strike & (Strike.Left | Strike.Right)) != 0) strike |= Strike.Circlet;
        if ((strike & Strike.Circlet) != 0) CircletDamage += amount;
        if ((strike & Strike.Pogo) != 0) PogoDamage = true;

        damage.TryGetValue(target, out var previous);
        var hits = previous | strike;
        damage[target] = hits;
        // Five strike flags give 32 possible combinations. Each event gets a stable snapshot
        // even after the effect and its target dictionary are reused.
        Combinations |= 1u << (int)hits;
    }

    internal static bool SameTarget(uint combinations, Strike required) {
        for (int hits = 0; combinations != 0; hits++, combinations >>= 1)
            if ((combinations & 1) != 0 && ((Strike)hits & required) == required) return true;
        return false;
    }

    internal void Clear() {
        damage.Clear();
        Combinations = 0;
        CircletDamage = 0;
        Blocked = PogoDamage = false;
    }
}
