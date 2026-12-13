using System;
using BepInEx.Configuration;
using HarmonyLib;
using SpeedrunGym.Coaching;

namespace SpeedrunGym.Source.Moves;

internal static class SilkWasteDetector {
    internal static ConfigEntry<bool> enabled = null!;

    internal static void BindConfig(ConfigFile config) {
        enabled = TechniqueCatalog.Get("silk-capacity").Enabled;
    }

    internal static void OnSilkGain(HeroController hero, HitInstance hitInstance) {
        if (!enabled.Value || !TechniqueCoach.CanObserve(hero)) return;

        bool generates = hitInstance.SilkGeneration switch {
            HitSilkGeneration.Full => true,
            HitSilkGeneration.FirstHit => hitInstance.IsFirstHit,
            _ => false,
        };
        var pd = PlayerData.instance;
        if (!generates || pd.silk < pd.CurrentSilkMax) return;

        CoachFeedback.Report("silk-capacity", "Silk capacity", CoachVerdict.Observed,
            "Spend silk before the next hit.", "Silk is already full");
    }
}

// ReSharper disable InconsistentNaming
[HarmonyPatch]
internal static class SilkWastePatches {
    [HarmonyPrefix]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.SilkGain), typeof(HitInstance))]
    private static void SilkGain(HeroController __instance, HitInstance hitInstance) {
        try {
            SilkWasteDetector.OnSilkGain(__instance, hitInstance);
        } catch (Exception e) {
            Log.Error(e);
        }
    }
}
