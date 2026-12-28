using R3;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class ClawlineHitHook {
    internal static Observable<ClawlineHit> ClawlineConnected() => HeroEvents.ForHero(hero => {
        // Walls and tinks also enter Enemy Bounce. Hooks leave it through Hook Bounce.
        bool hitEnemy = false;
        return HeroEvents.States(hero, h => h.harpoonDashFSM)
            .Where(state => {
                bool bounced = hitEnemy && state.Name == "Bounce Up";
                hitEnemy = state.Name == "Enemy Bounce" &&
                    (state.Fsm.LastTransition?.EventName == "HIT ENEMY" ||
                     state.Fsm.PreviousActiveState?.Name is "Tag Enemy Steal" or "Do Enemy Damage");
                return bounced;
            })
            .Select(_ => new ClawlineHit(Time.timeAsDouble, IsProtected(hero)));
    });

    internal static bool IsProtected(HeroController hero) {
        if (hero.cState.downspikeInvulnerabilitySteps > 0) return true;

        // Dash To Enemy disables this target's contact damage until the harpoon returns to Idle.
        var fsm = hero.harpoonDashFSM?.Fsm;
        if (fsm == null || fsm.ActiveStateName == "Idle") return false;
        var enemy = fsm.Variables.FindFsmGameObject("Enemy")?.Value;
        return enemy && DamageHero.TryGet(enemy, out var damager) && !damager.enabled;
    }
}
