using HarmonyLib;
using HutongGames.PlayMaker.Actions;

namespace SpeedrunGym.Game;

[HarmonyPatch, HarmonyWrapSafe]
internal static class ContactHooks {
    [HarmonyPostfix, HarmonyPatch(typeof(Downspike), nameof(Downspike.StartSlash))]
    private static void ThrustStarted(Downspike __instance) {
        var hero = HeroController.UnsafeInstance;
        if (!Runtime.Observing(hero) || hero.currentDownspike != __instance || Runtime.Game is not { } game) return;
        if (game.Height.Enabled) game.Height.Thrust(hero);
        game.Thrusts.Thrust(hero, Runtime.Now);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), typeof(bool))]
    private static void ThrustEnded(HeroController __instance) {
        if (Runtime.Observing(__instance) && __instance.cState.downSpiking)
            Runtime.Game?.Thrusts.EndThrust(__instance, Runtime.Now);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroCheckForBumpV2), nameof(HeroCheckForBumpV2.DoAction))]
    private static void SprintBump(HeroCheckForBumpV2 __instance) {
        if (__instance.State.Name != "Dashed") return;
        var hero = HeroController.UnsafeInstance;
        if (Runtime.Observing(hero) && hero.sprintFSM && hero.sprintFSM.Fsm == __instance.Fsm)
            Runtime.Game?.Vaults.Bump(hero, __instance.StoreHitBump.Value,
                __instance.StoreHitWall.Value, __instance.StoreHitHighWall.Value);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
    private static void BeforeDamage(HealthManager __instance, out int __state) => __state = __instance.hp;

    [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
    private static void Damaged(HealthManager __instance, HitInstance hitInstance, int __state) {
        var hero = HeroController.UnsafeInstance;
        if (Runtime.Observing(hero)) Runtime.Game?.Circlet.Damage(hero, __instance, hitInstance, __state);
    }
}
