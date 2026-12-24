using System;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game;

[HarmonyPatch]
internal static class HeroHooks {
    private readonly struct Recovery(HeroController hero) {
        internal bool Airborne { get; } = !hero.cState.onGround;
        internal float Remaining { get; } = hero.attack_cooldown;
    }

    private static ActionCapture? Active(HeroController hero) =>
        Runtime.Actions is { Running: true } actions && Runtime.Observing(hero) ? actions : null;

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.LookForQueueInput))]
    private static void Check(HeroController __instance) {
        try { Active(__instance)?.CheckQueues(__instance, Runtime.Now); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.CanJump))]
    private static void Eligible(HeroController __instance, bool __result) {
        Active(__instance)?.Movement.OnJumpEligibility(Runtime.Now, __result);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroJump), typeof(bool))]
    private static void Launch(HeroController __instance) => Active(__instance)?.BeginJump(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroJump), new Type[0])]
    private static void BasicLaunch(HeroController __instance) => Launch(__instance);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroJump), typeof(bool))]
    private static void Displaced(HeroController __instance) {
        try { Active(__instance)?.EndJump(__instance); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.LeftGround))]
    private static void Depart(HeroController __instance) {
        try { Active(__instance)?.LeftGround(__instance); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnHeroJumped))]
    private static void Jump(HeroController __instance) {
        try { Active(__instance)?.Jump(__instance, false); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnShuttleCockJump))]
    private static void Sprint(HeroController __instance) {
        try { Active(__instance)?.Jump(__instance, true); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.BackOnGround), typeof(bool))]
    private static void Land(HeroController __instance) {
        try { Active(__instance)?.Landing(__instance, Runtime.Now); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void StartDive(HeroController __instance) {
        try {
            var capture = Active(__instance);
            capture?.Movement.BeforeDownAttack(__instance);
            capture?.Observe(__instance, new(Runtime.Now, Control.Attack));
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void Dive(HeroController __instance) {
        try { Active(__instance)?.DownAttack(__instance); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroDash))]
    private static void DashRequested(HeroController __instance, out Recovery __state) {
        var capture = Active(__instance);
        __state = capture == null ? default : new(__instance);
        capture?.Observe(__instance, new(Runtime.Now, Control.Dash));
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroDash))]
    private static void DashStarted(HeroController __instance, Recovery __state) {
        try {
            if (Active(__instance) is not { } capture) return;
            var recovery = __state;
            capture.Cooldown(__instance, recovery.Airborne, recovery.Remaining);
            var state = __instance.cState;
            if (state.airDashing || state.dashing || state.isSprinting)
                capture.Dash(__instance, Runtime.Now, recovery.Airborne, recovery.Remaining);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetAttacksDash))]
    private static void RecoveryStart(HeroController __instance, out Recovery __state) =>
        __state = Active(__instance) == null ? default : new(__instance);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetAttacksDash))]
    private static void RecoveryEnd(HeroController __instance, Recovery __state) {
        var recovery = __state;
        Active(__instance)?.Cooldown(__instance, recovery.Airborne, recovery.Remaining);
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Attack))]
    private static void SwingRequest(HeroController __instance) => Active(__instance)?.Observe(__instance, new(Runtime.Now, Control.Attack));

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Attack))]
    private static void SwingExecuted(HeroController __instance, AttackDirection attackDir) {
        try {
            if (!__instance.cState.attacking) return;
            var direction = attackDir switch {
                AttackDirection.normal => Swing.Side,
                AttackDirection.downward => Swing.Down,
                _ => Swing.Up
            };
            Active(__instance)?.SwingStarted(__instance, Runtime.Now, direction);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearJumpInputState))]
    private static void ClearJump(HeroController __instance) => Active(__instance)?.Cleared(false);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearActionsInputState))]
    private static void ClearButtons(HeroController __instance) => Active(__instance)?.Cleared(true);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnCollisionEnter2D))]
    private static void Collision(HeroController __instance, Collision2D collision) {
        try { Active(__instance)?.Movement.OnCollision(__instance, collision); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnCollisionStay2D))]
    private static void Continued(HeroController __instance, Collision2D collision) => Collision(__instance, collision);
}

[HarmonyPatch]
internal static class GameHooks {
    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.BeginSceneTransition))]
    private static void Leaving() => Runtime.Plugin?.LeaveScene();

    [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.FinishedEnteringScene))]
    private static void Entering(GameManager __instance) {
        try {
            if (Runtime.Actions is not { Running: true } actions || __instance.GameState != GameState.ENTERING_LEVEL) return;
            var hero = __instance.hero_ctrl;
            if (hero && hero.sceneEntryGate && hero.gatePosition is GatePosition.left or GatePosition.right
                && hero.sceneEntryGate.name == __instance.entryGateName && hero.playerData.hasDash
                && !hero.exitedSuperDashing && !hero.exitedQuake)
                actions.Enter(hero);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(Fsm), nameof(Fsm.EnterState), typeof(FsmState))]
    private static void BeforeState(Fsm __instance, FsmState state) {
        try {
            string name = state.Name;
            if (name == "Flap Move") Runtime.Plugin?.Tools.Craw.OnFlap(__instance, state);
            if (Runtime.Actions is not { Running: true } actions) return;
            bool movement = actions.Movement.NeedsState(name);
            if (!movement && !actions.Combat.NeedsUpdate) return;
            var hero = HeroController.UnsafeInstance;
            if (!hero) return;
            bool combat = actions.Combat.NeedsState(__instance, hero, name);
            if ((!combat && !movement) || !Runtime.Observing(hero) || Time.timeScale <= 0) return;
            var now = Runtime.Now;
            if (combat) actions.Combat.OnState(hero, __instance, state, now);
            if (movement) actions.Movement.OnState(hero, __instance, state, now);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NailAttackBase), nameof(NailAttackBase.OnPlaySlash))]
    private static void Slash(NailAttackBase __instance) {
        try {
            var hero = HeroController.UnsafeInstance;
            if (Runtime.Actions is { Running: true } actions && Runtime.Observing(hero)) actions.OnSlash(hero, __instance);
        } catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NailSlash), nameof(NailSlash.PlaySlash))]
    private static void BasicSlash(NailSlash __instance) => Slash(__instance);

    [HarmonyPrefix, HarmonyPatch(typeof(InputHandler), nameof(InputHandler.Update))]
    private static bool GameInput() => Runtime.Plugin?.ProcessMenu() != true;
}
