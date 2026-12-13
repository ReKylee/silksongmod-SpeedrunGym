using System;
using BepInEx.Configuration;
using HarmonyLib;
using SpeedrunGym.Coaching;

namespace SpeedrunGym.Source.Moves;

internal static class SilkWasteDetector {
    internal static ConfigEntry<bool> enabled = null!;

    internal static void BindConfig(ConfigFile config) {
        enabled = config.Bind("Coaching - Combat",
            "Silk capacity",
            false,
            "Show a popup when a hit would generate silk while the silk spool is already full.");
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
            "The spool is full. Spend silk before more hits if the fight allows it.",
            "This hit could not add silk");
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
