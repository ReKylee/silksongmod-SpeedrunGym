using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace SpeedrunGym.Game;

[HarmonyPatch, HarmonyWrapSafe]
internal static class RecoilHooks {
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Targets() {
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.DownspikeBounce));
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.DownspikeBounceShort));
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.DownspikeBounceSlightlyShort));
    }

    [HarmonyPostfix]
    private static void Bounced(HeroController __instance, bool harpoonRecoil) {
        if (Runtime.Observing(__instance)) Runtime.Game?.Contacts.Bounce(__instance, harpoonRecoil);
    }
}
