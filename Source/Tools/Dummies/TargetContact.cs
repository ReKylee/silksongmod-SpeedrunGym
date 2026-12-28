using System.Reflection;
using HarmonyLib;
using SpeedrunGym.Game;
using UnityEngine;

namespace SpeedrunGym.Tools;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeDamage))]
internal static class TargetContact {
    // Keep the normal flinch and invulnerability frames for an effects-only hit.
    [HarmonyPrefix]
    private static void Before(GameObject go, ref bool ___takeNoDamage, out bool? __state) {
        __state = null;
        if (PracticeTools.Active?.Contact != DummyContactDamage.EffectOnly
            || !go || !go.GetComponentInParent<ReedTarget>()) return;

        __state = ___takeNoDamage;
        ___takeNoDamage = true;
    }

    // Harmonize 1.0.6 doesn't recognize Harmony finalizers.
#pragma warning disable HARMONIZE004
    [HarmonyFinalizer]
    private static void Restore(ref bool ___takeNoDamage, bool? __state) {
        if (__state is { } original) ___takeNoDamage = original;
    }
#pragma warning restore HARMONIZE004
}

// Some game versions re-enable contact damage after a hit.
[HarmonyPatch]
internal static class TargetContactToggle {
    private static readonly MethodInfo? toggle = AccessTools.DeclaredMethod(
        typeof(DamageHero), "ToggleDamaged", [typeof(DamageHero), typeof(bool)]);

    [HarmonyPrepare]
    private static bool Available() => toggle != null;

    [HarmonyTargetMethod]
    private static MethodBase Target() => toggle!;

    [HarmonyPrefix]
    private static bool Allow(DamageHero damageHero, bool enabled) =>
        !enabled || PracticeTools.Active?.Contact != DummyContactDamage.Off ||
        !damageHero || !damageHero.GetComponentInParent<ReedTarget>();
}
