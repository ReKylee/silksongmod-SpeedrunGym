using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using SpeedrunGym.Inputs;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch]
internal static class ActionTimingHook {
    private static readonly AccessTools.FieldRef<HeroController, double> canThrowTime =
        AccessTools.FieldRefAccess<HeroController, double>("canThrowTime");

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

    // Ground sprint can keep Quick Cast disabled until the player releases Sprint.
    // Count the first chance to enter the skid, even if they keep running.
    [HarmonyPrefix, HarmonyPatch(typeof(ListenForDash), "CheckInput")]
    private static void BeforeSprintRelease(ListenForDash __instance, float ___timer, bool __runOriginal) {
        if (!__runOriginal || !Moves.SkillTiming.WaitingForQueue || ___timer > 0 ||
            __instance.isNotPressed?.Name != "SKID END") return;

        var hero = HeroController.UnsafeInstance;
        if (hero != null && __instance.Fsm == hero.sprintFSM?.Fsm && !hero.IsPaused())
            CheckSprintCast(hero);
    }

    // The skid itself can accept a cast before ordinary control returns.
    [HarmonyPrefix, HarmonyPatch(typeof(ListenForToolThrow), nameof(ListenForToolThrow.OnUpdate))]
    private static void BeforeSprintThrow(ListenForToolThrow __instance, HeroController ___hc, bool __runOriginal) {
        if (!__runOriginal || !Moves.SkillTiming.WaitingForQueue || ___hc == null ||
            __instance.Fsm != ___hc.sprintFSM?.Fsm || ___hc.IsPaused()) return;

        if (__instance.IsActive.IsNone || __instance.IsActive.Value) CheckSprintCast(___hc);
    }

    private static void CheckSprintCast(HeroController hero) {
        double now = Time.timeAsDouble;
        if (hero.ThrowToolCooldownReady() && InputUpdate.SpearReady(hero, now, canThrowTime(hero)))
            Moves.SkillTiming.QueueChecked(now, accepted: false);
    }

    // RegainControl clears startWithToolThrow before ThrowTool sends the windup event.
    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "CanStartWithThrowTool")]
    private static void AfterToolCheck(bool __result, bool __runOriginal) {
        if (__runOriginal && __result) Moves.SkillTiming.QueueChecked(Time.timeAsDouble, accepted: true);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetInputQueues))]
    private static void Reset() => InputTiming.ResetActive();

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.LeaveScene))]
    private static void BeforeExit() => InputTiming.ResetActive();

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "OnDestroy")]
    private static void BeforeDestroy() => InputTiming.ResetActive();
}
