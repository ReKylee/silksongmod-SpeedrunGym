using System.Reflection;
using HarmonyLib;
using UnityEngine;
using SpeedrunGym.Game;

namespace SpeedrunGym.Tools;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeDamage))]
internal static class TargetContact {
    [HarmonyPrefix]
    private static void Before(HeroController __instance, GameObject go, bool ___takeNoDamage, out bool? __state) {
        __state = null;
        if (Runtime.Plugin?.Settings.ContactDamage.Value != DummyContactDamage.EffectOnly
            || !go || !go.GetComponentInParent<ReedTarget>()) return;

        __state = ___takeNoDamage;
        if (!___takeNoDamage) __instance.SetTakeNoDamage();
    }

#pragma warning disable HARMONIZE004
    [HarmonyFinalizer]
    private static void Restore(HeroController __instance, bool ___takeNoDamage, bool? __state) {
        if (__state is not { } original || !__instance || original == ___takeNoDamage) return;
        if (original) __instance.SetTakeNoDamage();
        else __instance.EndTakeNoDamage();
    }
#pragma warning restore HARMONIZE004
}

[HarmonyPatch]
internal static class TargetContactToggle {
    private static readonly MethodInfo? toggle = AccessTools.Method(typeof(DamageHero), "ToggleDamaged");

    [HarmonyPrepare]
    private static bool Available() => toggle != null;

    [HarmonyTargetMethod]
    private static MethodBase Target() => toggle!;

    [HarmonyPrefix]
    private static bool Allow(DamageHero damageHero, bool enabled) =>
        !enabled || Runtime.Plugin?.Settings.ContactDamage.Value != DummyContactDamage.Off ||
        !damageHero || !damageHero.GetComponentInParent<ReedTarget>();
}
