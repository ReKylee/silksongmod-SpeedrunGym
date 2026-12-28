using System;
using HarmonyLib;
using InControl;
using UnityEngine;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), "HeroDash", typeof(bool))]
internal static class DashHook {
    private readonly record struct DashStart(bool Queued, float AttackCooldown);

    [HarmonyPrefix]
    private static void BeforeDash(bool ___startWithDash, float ___attack_cooldown, out DashStart __state) =>
        __state = new DashStart(___startWithDash, ___attack_cooldown);

    [HarmonyPostfix]
    private static void AfterDash(HeroController __instance, bool startAlreadyDashing,
        bool __runOriginal, DashStart __state) {
        // EnterScene resumes the previous room's downward dash through this same method.
        if (!__runOriginal || startAlreadyDashing || !Moves.Dash.HasObservers) return;

        var state = __instance.cState;
        var (queued, cooldown) = __state;
        var direction = __instance.dashingDown ? Direction.Down
            : state.facingRight ? Direction.Right : Direction.Left;
        Moves.Dash.Raise(new Dash(Time.timeAsDouble, InputManager.CurrentTick, direction,
            state.airDashing, state.isBinding, ClawlineHitHook.IsProtected(__instance)) {
            InputDelay = queued ? TimeSpan.Zero : null,
            CooldownBefore = float.IsFinite(cooldown) ? GameTime.FromSeconds(Math.Max(0, cooldown)) : null
        });
    }
}
