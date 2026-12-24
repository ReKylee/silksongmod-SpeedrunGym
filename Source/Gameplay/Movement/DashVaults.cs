using SpeedrunGym.Attempts;
using SpeedrunGym.Events;

namespace SpeedrunGym.Gameplay;

internal enum Barrier { Clamber, Conveyor, Body }

internal sealed class DashVaults {
    internal Signal<Tick> VaultApproach { get; } = new();
    internal Signal<Tick> VaultCancelled { get; } = new();
    internal Signal<Tick> Vaulted { get; } = new();
    internal Signal<Barrier> VaultBlocked { get; } = new();

    internal bool Observed => Vaulted.Observed || VaultBlocked.Observed || VaultApproach.Observed || VaultCancelled.Observed;
    internal bool ApproachingVault { get; private set; }

    internal void BeginVault(Tick now) {
        if (ApproachingVault) VaultCancelled.Emit(now);
        ApproachingVault = true;
        VaultApproach.Emit(now);
    }

    internal void EndVault(Tick now, bool vaulted, Barrier? obstacle) {
        Reset();
        if (vaulted) Vaulted.Emit(now);
        else if (obstacle is { } face) VaultBlocked.Emit(face);
        VaultCancelled.Emit(now);
    }

    internal void Reset() => ApproachingVault = false;
}
