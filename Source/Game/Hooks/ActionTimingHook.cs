using HarmonyLib;
using SpeedrunGym.Inputs;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch]
internal static class ActionTimingHook {
    // The game retries queued input here before it decrements cooldowns.
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "LookForQueueInput")]
    private static void BeforeInput(HeroController __instance, InputHandler ___inputHandler, bool ___isGameplayScene,
        bool ___dashQueuing, int ___dashQueueSteps, double ___canThrowTime) {
        if (!InputTiming.AnyActive) return;
        var hero = __instance;
        if (!___isGameplayScene || hero.IsPaused() || hero.IsInputBlocked() || InteractManager.BlockingInteractable != null) {
            InputTiming.ResetActive();
            return;
        }

        var update = new InputUpdate(hero, Time.timeAsDouble, hero.acceptingInput && !hero.controlReqlinquished,
            ___dashQueuing && ___dashQueueSteps <= hero.DASH_QUEUE_STEPS, ___canThrowTime);
        InputTiming.Read(update, ___inputHandler.inputActions);
    }

    // RegainControl clears startWithToolThrow before ThrowTool sends the windup event.
    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "CanStartWithThrowTool")]
    private static void AfterToolCheck(bool __result) {
        if (!__result) return;
        var timing = Moves.SkillTiming;
        if (!timing.Active) return;
        timing.Reset();
        timing.Sample(Time.timeAsDouble, ready: true, held: true, pressed: false);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetInputQueues))]
    private static void Reset() => InputTiming.ResetActive();

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.LeaveScene))]
    private static void BeforeExit() => InputTiming.ResetActive();

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "OnDestroy")]
    private static void BeforeDestroy() => InputTiming.ResetActive();
}
