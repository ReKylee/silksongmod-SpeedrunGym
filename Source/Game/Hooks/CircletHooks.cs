using HarmonyLib;
using HutongGames.PlayMaker;

namespace SpeedrunGym.Game;

[HarmonyPatch, HarmonyWrapSafe]
internal static class CircletHooks {
    [HarmonyPostfix, HarmonyPatch(typeof(Fsm), nameof(Fsm.EnterState), typeof(FsmState))]
    private static void Checked(Fsm __instance, FsmState? state) {
        if (state?.Name == "Check" && __instance.Name == CircletReader.Cooldown && Runtime.Observing(HeroController.UnsafeInstance))
            Runtime.Game?.Circlet.Checked(__instance, Runtime.Now);
    }
}
