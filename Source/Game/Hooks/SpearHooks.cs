using HarmonyLib;
using HutongGames.PlayMaker.Actions;

namespace SpeedrunGym.Game;

[HarmonyPatch, HarmonyWrapSafe]
internal static class SpearHooks {
    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.GetWillThrowTool))]
    private static void Selected(HeroController __instance, bool reportFailure) {
        if (reportFailure && Runtime.Observing(__instance)) Runtime.Game?.Spear.ToolSelection(Runtime.Now);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AnimatorPlay), nameof(AnimatorPlay.OnEnter))]
    private static void Thunk(AnimatorPlay __instance) {
        if (__instance.State?.Name != "Needle Thunk Cancel?" || __instance.stateName.Value != "Thunk") return;
        var hero = HeroController.UnsafeInstance;
        if (Runtime.Observing(hero)) Runtime.Game?.Spear.Thunk(hero, __instance.Fsm);
    }
}
