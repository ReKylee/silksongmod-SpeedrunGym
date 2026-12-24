using System.Reflection;
using HarmonyLib;
using SpeedrunGym.Tools;

namespace SpeedrunGym.Game;

[HarmonyPatch]
internal static class TargetToggleHooks {
    private static readonly MethodInfo? toggle = AccessTools.Method(typeof(DamageHero), "ToggleDamaged");

    [HarmonyPrepare]
    private static bool Available() => toggle != null;

    [HarmonyTargetMethod]
    private static MethodBase Target() => toggle!;

    [HarmonyPrefix]
    private static bool Allow(DamageHero damageHero, bool enabled) =>
        !enabled || Runtime.Context?.Settings.ContactDamage.Value != DummyContactDamage.Off ||
        !damageHero || !damageHero.GetComponentInParent<ReedTarget>();
}
