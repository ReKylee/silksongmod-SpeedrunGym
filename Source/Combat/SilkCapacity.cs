using System;
using SpeedrunGym.Attempts;

namespace SpeedrunGym.Combat;

internal sealed class SilkCapacity {
    internal ChainGroup Spends { get; } = new();
    internal event Action? Wasted;
    internal event Action<Tick>? Spent, Attacked;

    internal void Waste() => Wasted?.Invoke();
    internal void Spend(Tick now) => Spent?.Invoke(now);
    internal void Attack(Tick now) => Attacked?.Invoke(now);
}
