using System;
using HarmonyLib;
using SpeedrunGym.Configuration;
using UnityEngine;

namespace SpeedrunGym.Tools;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeDamage))]
internal static class TargetContact {
    internal static Func<DummyContactDamage?>? ReadMode;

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
        if (ReadMode?.Invoke() != DummyContactDamage.EffectOnly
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

// Reject contact before the hero buffers a hit. Clawline owns temporary changes to DamageHero.enabled.
[HarmonyPatch(typeof(HeroBox), nameof(HeroBox.TakeDamageFromDamager))]
internal static class TargetContactGate {
    [HarmonyPrefix]
    private static bool Allow(DamageHero __0) =>
        TargetContact.ReadMode?.Invoke() != DummyContactDamage.Off || !__0 || !__0.GetComponentInParent<ReedTarget>();
}
