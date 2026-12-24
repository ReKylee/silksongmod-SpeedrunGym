using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;

namespace SpeedrunGym.Game;

internal sealed class VaultReader(DashVaults vaults) {
    private (bool Hit, bool High) bump;

    internal void SprintState(HeroController hero, string state, Tick now) {
        if (state == "Dashed") {
            bump = default;
            vaults.BeginVault(now);
        }
        else if (vaults.ApproachingVault && state != "Dash To Vault") {
            bool vaulted = state == "Vault!";
            var barrier = !vaulted && bump.Hit ? Blocker(hero) : null;
            vaults.EndVault(now, vaulted, barrier);
        }
    }

    internal void Bump(bool hit, bool high) {
        if (vaults.ApproachingVault) bump = (hit || high, high);
    }

    private Barrier? Blocker(HeroController hero) {
        var variables = hero.sprintFSM.FsmVariables;
        if (variables.FindFsmBool("Is Clamber Blocked")?.Value == true) return Barrier.Clamber;
        if (variables.FindFsmBool("On Conveyor")?.Value == true) return Barrier.Conveyor;
        return bump.High ? Barrier.Body : null;
    }
}
