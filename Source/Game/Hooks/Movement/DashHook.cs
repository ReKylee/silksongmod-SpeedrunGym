using System;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), "HeroDash", typeof(bool))]
internal static class DashHook {
    internal static readonly Hook<Dash> Dashed = new();

    private readonly record struct DashStart(bool Queued, float AttackCooldown);

    [HarmonyPrefix]
    private static void BeforeDash(bool ___startWithDash, float ___attack_cooldown, out DashStart __state) =>
        __state = new DashStart(___startWithDash, ___attack_cooldown);

    [HarmonyPostfix]
    private static void AfterDash(HeroController __instance, bool startAlreadyDashing,
        bool __runOriginal, DashStart __state) {
        // EnterScene resumes the previous room's downward dash through this same method.
        if (!__runOriginal || startAlreadyDashing || !Dashed.HasObservers) return;

        var state = __instance.cState;
        var (queued, cooldown) = __state;
        var direction = __instance.dashingDown ? Direction.Down
            : state.facingRight ? Direction.Right : Direction.Left;
        // Another technique may still be waiting for a swing from the previous dash.
        Control.Attack.Timing.Reset();
        Dashed.Raise(new Dash(Time.timeAsDouble, InputManager.CurrentTick, direction,
            state.airDashing, state.isBinding, ClawlineHitHook.IsProtected(__instance)) {
            InputDelay = queued ? TimeSpan.Zero : null,
            CooldownBefore = float.IsFinite(cooldown) ? GameTime.FromSeconds(Math.Max(0, cooldown)) : null
        });
    }
}

[HarmonyPatch]
internal static class DownDashHook {
    internal static readonly Hook<DownDashEnd> Ended = new();

    // Dash clears dashingDown when it reaches the floor. Only a dash with time
    // left then applies horizontal dash speed instead of ending on the spot.
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "Dash")]
    private static void BeforeStep(HeroController __instance, out bool __state) =>
        __state = Ended.HasObservers && __instance.dashingDown && __instance.cState.onGround;

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "Dash")]
    private static void AfterStep(HeroController __instance, Rigidbody2D ___rb2d, bool __state, bool __runOriginal) {
        if (!__runOriginal || !__state || __instance.dashingDown) return;
        bool glided = __instance.cState.dashing && Mathf.Abs(___rb2d.linearVelocity.x) > 0;
        Ended.Raise(new DownDashEnd(Time.timeAsDouble, glided));
    }

    // The dash can also end in midair or on a hard landing without ever turning forward.
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "CancelDash", typeof(bool))]
    private static void BeforeCancel(HeroController __instance, bool __runOriginal) {
        if (__runOriginal && __instance.dashingDown && Ended.HasObservers)
            Ended.Raise(new DownDashEnd(Time.timeAsDouble, Glided: false));
    }
}
