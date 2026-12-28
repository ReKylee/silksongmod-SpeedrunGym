using HarmonyLib;
using SpeedrunGym.Game;
using UnityEngine;

namespace SpeedrunGym.Tools;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeDamage))]
internal static class TargetContact {
    // Older versions lack this field. Skip the field binding and leave dummy contacts off there.
    internal static bool SupportsHitEffects { get; } =
        AccessTools.DeclaredField(typeof(HeroController), "blockDamage") is { IsStatic: false } field &&
        field.FieldType == typeof(bool);

    [HarmonyPrepare]
    private static bool Prepare() => SupportsHitEffects;

    // takeNoDamage only protects health. blockDamage also skips delivery and rosary loss
    // while preserving the game's recoil and invulnerability frames.
    [HarmonyPrefix]
    private static void Before(GameObject go, ref bool ___blockDamage, out bool? __state) {
        __state = null;
        if (PracticeTools.Active?.Contact != DummyContactDamage.EffectOnly
            || !go || !go.GetComponentInParent<ReedTarget>()) return;

        __state = ___blockDamage;
        ___blockDamage = true;
    }

    // Harmonize 1.0.6 doesn't recognize Harmony finalizers.
#pragma warning disable HARMONIZE004
    [HarmonyFinalizer]
    private static void Restore(ref bool ___blockDamage, bool? __state) {
        if (__state is { } original) ___blockDamage = original;
    }
#pragma warning restore HARMONIZE004
}

// Clawline and ResetRecordedDamagers both restore contacts. Let the game finish
// its bookkeeping, then keep the dummy disabled regardless of which path ran.
[HarmonyPatch(typeof(DamageHero), "OnEnable")]
internal static class TargetContactToggle {
    [HarmonyPostfix]
    private static void Enabled(DamageHero __instance) {
        if (PracticeTools.Active?.Contact == DummyContactDamage.Off && __instance.GetComponentInParent<ReedTarget>())
            __instance.enabled = false;
    }
}
