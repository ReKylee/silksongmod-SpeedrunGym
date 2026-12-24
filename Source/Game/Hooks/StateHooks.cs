using HarmonyLib;

namespace SpeedrunGym.Game;

[HarmonyPatch(typeof(HeroControllerStates), nameof(HeroControllerStates.SetState)), HarmonyWrapSafe]
internal static class StateHooks {
    [HarmonyPrefix]
    private static void Before(HeroControllerStates __instance, out (bool Sprint, bool Bind) __state) =>
        __state = (__instance.isSprinting, __instance.isBinding);

    [HarmonyPostfix]
    private static void After(HeroControllerStates __instance, (bool Sprint, bool Bind) __state) {
        var before = __state;
        bool sprintChanged = __instance.isSprinting != before.Sprint;
        bool startedBind = __instance.isBinding && !before.Bind;
        if (!sprintChanged && !startedBind) return;

        var hero = HeroController.UnsafeInstance;
        if (!Runtime.Observing(hero) || hero.cState != __instance) return;
        var inputs = Runtime.Game!.Inputs;
        if (sprintChanged) (__instance.isSprinting ? inputs.SprintStarted : inputs.SprintStopped).Emit(Runtime.Now);
        if (startedBind) inputs.Cast.Performed.Emit(Runtime.Now);
    }
}
