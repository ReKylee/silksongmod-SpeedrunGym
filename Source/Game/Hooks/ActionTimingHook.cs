using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch]
internal static class ActionTimingHook {
    private static readonly AccessTools.FieldRef<HeroController, double> canThrowTime =
        AccessTools.FieldRefAccess<HeroController, double>("canThrowTime");

    // The game retries queued input here before it decrements cooldowns.
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "LookForQueueInput")]
    private static void BeforeInput(HeroController __instance, InputHandler ___inputHandler, bool ___isGameplayScene,
        bool ___dashQueuing, int ___dashQueueSteps, double ___canThrowTime,
        bool ___queuedWallJumpInterrupt, int ___wallJumpChainStepsLeft) {
        var hero = __instance;
        bool wall = WallJumpHook.PrepareReachCheck(hero, ___isGameplayScene, ___queuedWallJumpInterrupt);
        bool timing = InputTiming.AnyActive;
        if (!wall && !timing) return;

        if (!___isGameplayScene || hero.IsPaused() || hero.IsInputBlocked() || InteractManager.BlockingInteractable != null) {
            if (wall) WallJumpHook.Reset();
            InputTiming.ResetActive();
            return;
        }

        double now = Time.timeAsDouble;
        if (timing) {
            var update = new InputUpdate(hero, now, hero.acceptingInput && !hero.controlReqlinquished,
                ___dashQueuing && ___dashQueueSteps <= hero.DASH_QUEUE_STEPS, ___canThrowTime);
            InputTiming.Read(update, ___inputHandler.inputActions);
        }
        if (wall) WallJumpHook.CheckReach(hero, ___wallJumpChainStepsLeft, now);
    }

    // Ground sprint can keep Quick Cast disabled until the player releases Sprint.
    // Count the first chance to enter the skid, even if they keep running.
    [HarmonyPrefix, HarmonyPatch(typeof(ListenForDash), "CheckInput")]
    private static void BeforeSprintRelease(ListenForDash __instance, float ___timer, bool __runOriginal) {
        if (!__runOriginal || !Control.Skill.Timing.WaitingForQueue || ___timer > 0 ||
            __instance.isNotPressed?.Name != "SKID END") return;

        var hero = HeroController.UnsafeInstance;
        if (hero != null && __instance.Fsm == hero.sprintFSM?.Fsm && !hero.IsPaused())
            CheckSprintCast(hero);
    }

    // The skid itself can accept a cast before ordinary control returns.
    [HarmonyPrefix, HarmonyPatch(typeof(ListenForToolThrow), nameof(ListenForToolThrow.OnUpdate))]
    private static void BeforeSprintThrow(ListenForToolThrow __instance, HeroController ___hc, bool __runOriginal) {
        if (!__runOriginal || !Control.Skill.Timing.WaitingForQueue || ___hc == null ||
            __instance.Fsm != ___hc.sprintFSM?.Fsm || ___hc.IsPaused()) return;

        if (__instance.IsActive.IsNone || __instance.IsActive.Value) CheckSprintCast(___hc);
    }

    private static void CheckSprintCast(HeroController hero) {
        double now = Time.timeAsDouble;
        if (hero.ThrowToolCooldownReady() && InputUpdate.SpearReady(hero, now, canThrowTime(hero)))
            Control.Skill.Timing.QueueChecked(now, accepted: false);
    }

    // RegainControl clears startWithToolThrow before ThrowTool sends the windup event.
    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "CanStartWithThrowTool")]
    private static void AfterToolCheck(bool __result, bool __runOriginal) {
        if (__runOriginal && __result) Control.Skill.Timing.QueueChecked(Time.timeAsDouble, accepted: true);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetInputQueues))]
    private static void Reset() => InputTiming.ResetActive();

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.LeaveScene))]
    private static void BeforeExit() {
        InputTiming.ResetActive();
        WallJumpHook.Reset();
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "OnDestroy")]
    private static void BeforeDestroy(HeroController __instance) {
        // Awake destroys duplicate heroes without changing the active instance.
        if (!ReferenceEquals(__instance, HeroController.UnsafeInstance)) return;
        HeroEvents.Clear();
        InputTiming.ResetActive();
    }
}
