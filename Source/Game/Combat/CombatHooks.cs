using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;

namespace SpeedrunGym.Game;

[HarmonyPatch]
internal static class BounceHooks {
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Bounces() {
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.DownspikeBounce));
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.DownspikeBounceShort));
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.DownspikeBounceSlightlyShort));
    }

    [HarmonyPostfix]
    private static void Contact(HeroController __instance, bool harpoonRecoil) {
        try {
            if (Runtime.Combat is { NeedsUpdate: true } combat && Runtime.Observing(__instance))
                combat.OnBounce(__instance, Runtime.Now, harpoonRecoil);
        } catch (Exception error) { Log.Error(error); }
    }
}

[HarmonyPatch]
internal static class CombatHooks {
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ThrowTool))]
    private static void Throw(HeroController __instance, bool isAutoThrow, out int __state) {
        __state = 0;
        try {
            if (isAutoThrow || Runtime.Combat is not { NeedsUpdate: true } combat || !Runtime.Observing(__instance)) return;
            combat.BeforeThrow(__instance, Runtime.Now);
            if (combat.PinCapacity) __state = combat.BeforeSpend(__instance);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ThrowTool))]
    private static void Thrown(HeroController __instance, int __state) {
        try {
            if (__state > 0 && Runtime.Combat is { PinCapacity: true } combat && Runtime.Observing(__instance)
                && (__instance.cState.isUsingSilkSkill || __instance.playerData.silk < __state))
                combat.SpentSilk(Runtime.Now);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.GetWillThrowTool))]
    private static void Tool(HeroController __instance, bool reportFailure) {
        try {
            if (reportFailure && Runtime.Combat is { Spear.WatchingDirection: true } combat && Runtime.Observing(__instance))
                combat.DirectionalCast(__instance, Runtime.Now);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AnimatorPlay), nameof(AnimatorPlay.OnEnter))]
    private static void Wall(AnimatorPlay __instance) {
        try {
            if (Runtime.Combat is not { Spear.WatchingWall: true } combat
                || __instance.State.Name != "Needle Thunk Cancel?" || __instance.stateName.Value != "Thunk") return;
            var hero = HeroController.UnsafeInstance;
            if (Runtime.Observing(hero) && __instance.Fsm == hero.silkSpecialFSM?.Fsm) combat.Spear.OnWall();
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Fsm), nameof(Fsm.EnterState), typeof(FsmState))]
    private static void Checked(Fsm __instance, FsmState state) {
        try {
            if (state.Name == "Check" && Runtime.Combat is { Circlet: true } combat
                && combat.Effects.Checking(__instance) && Runtime.Observing(HeroController.UnsafeInstance))
                combat.Effects.Checked(__instance, Runtime.Now);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
    private static void BeforeDamage(HealthManager __instance, out int __state) => __state = __instance.hp;

    [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
    private static void Damage(HealthManager __instance, HitInstance hitInstance, int __state) {
        try {
            if (Runtime.Combat is not { Effects.Watching: true } combat) return;
            var hero = HeroController.UnsafeInstance;
            if (Runtime.Observing(hero)) combat.Effects.Damage(hero, __instance, hitInstance, __state);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.SilkGain), typeof(HitInstance))]
    private static void Gain(HeroController __instance, HitInstance hitInstance) {
        try {
            if (Runtime.Combat is { Capacity: true } combat && Runtime.Observing(__instance))
                combat.OnSilkGain(__instance.playerData, hitInstance);
        } catch (Exception error) { Log.Error(error); }
    }
}
