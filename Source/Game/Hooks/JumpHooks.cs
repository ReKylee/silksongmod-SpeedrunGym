using HarmonyLib;

namespace SpeedrunGym.Game;

[HarmonyPatch(typeof(HeroController)), HarmonyWrapSafe]
internal static class JumpHooks {
    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.ClearJumpInputState))]
    private static void BeforeClearJumpInput(HeroController __instance, out bool __state) =>
        __state = Runtime.Observing(__instance) && Runtime.Game?.Inputs.Jump.Held == true;

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.ClearJumpInputState))]
    private static void ClearJumpInput(HeroController __instance, bool __state) {
        if (__state && Runtime.Observing(__instance)) Runtime.Game?.Jumps.ClearInput();
    }

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.CanJump))]
    private static void Eligibility(HeroController __instance, bool __result) {
        if (Runtime.Game?.Session.Thrusts is { Active: true } thrusts && Runtime.Observing(__instance))
            thrusts.JumpEligibility(Runtime.Now, __result);
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.HeroJump), typeof(bool))]
    private static void BeforeJump(HeroController __instance, out bool __state) {
        __state = !__instance.cState.onGround;
        if (!__state && Runtime.Observing(__instance)) Runtime.Game?.Height.BeforeJump(__instance);
    }

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.HeroJump), typeof(bool))]
    private static void Jumped(HeroController __instance, bool checkSprint, bool __state) {
        if (Runtime.Observing(__instance)) Runtime.Game?.Jumps.Jump(__instance, Runtime.Now, __state, checkSprint);
    }

    // A buffered sprint is applied after HeroJump(false) returns to RegainControl.
    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.RegainControl), typeof(bool))]
    private static void ControlRestored(HeroController __instance) {
        if (Runtime.Observing(__instance)) Runtime.Game?.Jumps.RegainedControl(__instance, Runtime.Now);
    }

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.HeroJumpNoEffect))]
    private static void ScriptedJump(HeroController __instance) {
        if (Runtime.Observing(__instance)) Runtime.Game?.Inputs.ScriptedJumped.Emit(Runtime.Now);
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.LeftGround))]
    private static void BeforeDeparture(HeroController __instance, out bool __state) =>
        __state = __instance.cState.onGround;

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.LeftGround))]
    private static void Departed(HeroController __instance, bool __state) {
        if (!__state || !Runtime.Observing(__instance) || Runtime.Game?.Session.Edges is not { Observed: true } edges) return;
        var state = __instance.cState;
        if (!state.onGround && !state.jumping && !state.wallJumping && !state.doubleJumping && !state.downSpikeBouncing)
            edges.LeaveEdge(Runtime.Now, __instance.ledgeBufferSteps);
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.BackOnGround), typeof(bool))]
    private static void BeforeLanding(HeroController __instance, out bool __state) =>
        __state = __instance.cState.onGround;

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.BackOnGround), typeof(bool))]
    private static void Landed(HeroController __instance, bool __state) {
        if (!__state && Runtime.Observing(__instance) && __instance.cState.onGround)
            Runtime.Game?.Jumps.Landing(__instance, Runtime.Now);
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.TryQueueWallJumpInterrupt))]
    private static void BeforeWallQueue(HeroController __instance, out bool __state) =>
        __state = __instance.queuedWallJumpInterrupt;

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.TryQueueWallJumpInterrupt))]
    private static void WallQueued(HeroController __instance, bool __state, bool __result) {
        if (!__state && Runtime.Observing(__instance))
            Runtime.Game?.Walls.WallQueued(__instance, Runtime.Now, __result);
    }

    // DoWallJump clears the flag. Only a jump executed inside this call spends the queue.
    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.TryDoWallJumpFromMove))]
    private static void BeforeWallMove(HeroController __instance, out GameReader? __state) {
        __state = __instance.queuedWallJumpInterrupt && Runtime.Observing(__instance) ? Runtime.Game : null;
        if (__state != null) __state.Jumps.ExecutingQueue = true;
    }

#pragma warning disable HARMONIZE004
    [HarmonyFinalizer, HarmonyPatch(nameof(HeroController.TryDoWallJumpFromMove))]
    private static void AfterWallMove(GameReader? __state) {
        if (__state != null && __state == Runtime.Game) __state.Jumps.ExecutingQueue = false;
    }
#pragma warning restore HARMONIZE004

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.DoWallJump))]
    private static void WallJumped(HeroController __instance) {
        if (Runtime.Observing(__instance)) Runtime.Game?.Jumps.WallJump(__instance, Runtime.Now);
    }
}
