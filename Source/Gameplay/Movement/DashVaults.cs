using SpeedrunGym.Attempts;
using SpeedrunGym.Events;

namespace SpeedrunGym.Gameplay;

internal enum Barrier { Wall, Low, High, Overhang, Short, Blocked, Conveyor, Clamber, Body }

internal readonly struct VaultObstacle(Barrier kind, float? gap = null, bool accelerating = false) {
    internal Barrier Kind { get; } = kind;
    internal float? Gap { get; } = gap;
    internal bool Accelerating { get; } = accelerating;
}

internal sealed class DashVaults {
    internal Signal<Tick> VaultApproach { get; } = new();
    internal Signal<Tick> VaultCancelled { get; } = new();
    internal Signal<float?> Vaulted { get; } = new();
    internal Signal<VaultObstacle> VaultBlocked { get; } = new();

    internal bool Observed => Vaulted.Observed || VaultBlocked.Observed || VaultApproach.Observed || VaultCancelled.Observed;
    internal bool ApproachingVault { get; private set; }

    internal void BeginVault(Tick now) {
        if (ApproachingVault) VaultCancelled.Emit(now);
        ApproachingVault = true;
        VaultApproach.Emit(now);
    }

    internal void EndVault(Tick now, bool vaulted, float? clearance, VaultObstacle? obstacle) {
        Reset();
        if (vaulted) Vaulted.Emit(clearance);
        else if (obstacle is { } face) VaultBlocked.Emit(face);
        VaultCancelled.Emit(now);
    }

    internal void Reset() => ApproachingVault = false;
}
