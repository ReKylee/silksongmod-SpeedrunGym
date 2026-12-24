using System;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;

namespace SpeedrunGym.Game;

[HarmonyPatch]
internal static class MovementHooks {
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.TryQueueWallJumpInterrupt))]
    private static void BeforeQueue(HeroController __instance, out bool __state) =>
        __state = __instance.queuedWallJumpInterrupt;

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.TryQueueWallJumpInterrupt))]
    private static void AfterQueue(HeroController __instance, bool __state) {
        if (__state || !__instance.queuedWallJumpInterrupt || !Runtime.Observing(__instance)) return;
        try { Runtime.Movement?.OnWallQueue(Runtime.Now); }
        catch (Exception e) { Log.Error(e); }
    }

    // A queue check can be informational. Only the executing call owns a queued launch.
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.TryDoWallJumpFromMove))]
    private static void BeforeWallMove(HeroController __instance) =>
        Runtime.Movement?.ExecutingQueue(__instance.queuedWallJumpInterrupt && Runtime.Observing(__instance));

#pragma warning disable HARMONIZE004
    [HarmonyFinalizer, HarmonyPatch(typeof(HeroController), nameof(HeroController.TryDoWallJumpFromMove))]
    private static void AfterWallMove() => Runtime.Movement?.ExecutingQueue(false);
#pragma warning restore HARMONIZE004

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DoWallJump))]
    private static void WallJump(HeroController __instance) {
        if (!Runtime.Observing(__instance)) return;
        try { Runtime.Movement?.OnWallJump(__instance, Runtime.Now); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroCheckForBumpV2), "DoAction")]
#pragma warning disable HARMONIZE001
    private static void Bump(HeroCheckForBumpV2 __instance) {
#pragma warning restore HARMONIZE001
        if (__instance.State.Name != "Dashed") return;
        try {
            var hero = HeroController.UnsafeInstance;
            if (Runtime.Observing(hero) && hero.sprintFSM && __instance.Fsm == hero.sprintFSM.Fsm)
                Runtime.Movement?.OnBump(hero, __instance.StoreHitWall.Value);
        }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Downspike))]
    private static void Thrust(HeroController __instance) {
        if (!Runtime.Observing(__instance)) return;
        try { Runtime.Movement?.OnThrust(__instance, Runtime.Now); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Downspike), nameof(Downspike.StartSlash))]
    private static void Slash(Downspike __instance) {
        var hero = HeroController.UnsafeInstance;
        if (hero && hero.currentDownspike == __instance) Thrust(hero);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroAnimationController), nameof(HeroAnimationController.UpdateState))]
    private static void LandingAnimation(HeroAnimationController __instance, ActorStates newState) {
        if (newState is not (ActorStates.idle or ActorStates.running)) return;
        try {
            var hero = __instance.heroCtrl;
            if (Runtime.Observing(hero) && (hero.cState.downSpiking || hero.cState.downSpikeRecovery))
                Runtime.Movement?.LandPogo(hero, Runtime.Now, newState == ActorStates.idle);
        }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), typeof(bool))]
    private static void EndThrust(HeroController __instance) {
        if (!Runtime.Observing(__instance)) return;
        try { Runtime.Movement?.EndThrust(__instance, Runtime.Now); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), new Type[0])]
    private static void Finish(HeroController __instance) => EndThrust(__instance);
}
