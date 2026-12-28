using System;
using HarmonyLib;
using HutongGames.PlayMaker;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class JumpHook {
    internal static readonly Hook<Jump> Jumped = new(Reset);

    private readonly record struct Launch(bool UsedLedgeGrace, bool Queued);

    private static double? leftGroundAt;

    internal static void Reset() => leftGroundAt = null;

    [HarmonyPatch]
    private static class Patches {
        // LeftGround sets the grace counter only on a grounded to airborne transition.
        // CanJump consumes the counter, so it cannot tell us the start time at launch.
        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "LeftGround", typeof(bool))]
        private static void BeforeLeavingGround(HeroController __instance) {
            if (!Jumped.HasObservers || !__instance.cState.onGround) return;
            leftGroundAt = __instance.cState is { wasOnGround: true, jumping: false } ? Time.timeAsDouble : null;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "HeroJump", typeof(bool))]
        private static void BeforeJump(HeroController __instance, bool checkSprint,
            bool ___startWithTinyJump, bool ___startWithWallsprintLaunch, bool ___startWithAnyJump,
            bool ___startWithFullJump, bool ___jumpPressedWhileRelinquished, out Launch __state) {
            __state = default;
            if (!Jumped.HasObservers) return;

            // A Stepjump repress can use a fresh grace counter during ascent.
            // Only a departure observed outside a jump counts as leaving a ledge.
            var state = __instance.cState;
            bool ledge = leftGroundAt.HasValue && checkSprint && !state.onGround && !state.doubleJumping
                && !___startWithTinyJump && !___startWithWallsprintLaunch;
            bool queued = ___startWithAnyJump || ___startWithFullJump || ___jumpPressedWhileRelinquished;
            __state = new Launch(ledge, queued);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "HeroJump", typeof(bool))]
        private static void AfterJump(HeroController __instance, bool checkSprint, bool __runOriginal, Launch __state) {
            if (!__runOriginal || !Jumped.HasObservers) return;

            // The sprint FSM calls HeroJump(false) before it sets shuttleCock in RegainControl.
            bool fromSprint = !checkSprint && FsmExecutionStack.ExecutingFsm is { PreviousActiveState.Name: "Jump" } fsm
                && fsm == __instance.sprintFSM?.Fsm;
            var (usedLedgeGrace, queued) = __state;
            var now = Time.timeAsDouble;
            var departure = leftGroundAt;
            leftGroundAt = null;
            Jumped.Raise(new Jump(now, InputManager.CurrentTick, usedLedgeGrace,
                fromSprint || __instance.cState.shuttleCock, ((Component)__instance).transform.position.y) {
                RisePerTick = __instance.JUMP_SPEED * Time.fixedDeltaTime,
                InputDelay = queued ? TimeSpan.Zero : null,
                TimeOffLedge = usedLedgeGrace && departure is { } left && left <= now ? GameTime.FromSeconds(now - left) : null
            });
        }
    }
}
