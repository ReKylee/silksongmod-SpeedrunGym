using System;
using R3;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class WallJumpHook {
    internal static readonly Hook<WallJump> Launched = new();

    private static readonly Hook<WallJumpBlocked> Blocked = new(Reset);

    private const double MissWindow = .2;
    private const double ContactWindow = .15;

    private static bool facingRight;
    private static WallApproach approach;
    private static JumpInput jump;
    private static InputSample? slideStarted;

    /// <summary>
    /// Turning starts a new approach. Losing eligibility clears reach times but leaves
    /// an early press pending until Hornet reaches the wall or the miss window closes.
    /// </summary>
    private struct WallApproach {
        internal InputSample? Reached;
        internal double? LeftReach;
        internal WallJumpBlocked? EarlyPress;
    }

    /// <summary>
    /// Once the game queues a jump, later button changes must leave its repress timing
    /// intact until <c>DoWallJump</c> consumes the queued press.
    /// </summary>
    private struct JumpInput {
        internal InputSample? QueuedAt;
        internal ulong? DirectTick, LastBlockedTick;
        internal ButtonChange? Repress;
        private ButtonChange? release;

        internal void Read(ButtonChange edge) {
            if (QueuedAt.HasValue) return;
            Repress = null;
            if (edge.CanMeasureJumpRepress) {
                if (!edge.Pressed) {
                    release = edge;
                    return;
                }
                if (release is { } prior && edge.Time >= prior.Time &&
                    edge.Time <= ButtonChange.JumpRepressWindow.DeadlineAfter(prior.Time))
                    Repress = edge;
            }
            release = null;
        }
    }

    /// <summary>
    /// Observe queued presses and contact time only while wall practice is active.
    /// </summary>
    internal static Observable<GameEvent> ObserveAttempts() =>
        Observable.Create<GameEvent>(observer => {
            IDisposable Listen<T>(Observable<T> events, Action<T> handle) =>
                events.Subscribe(handle, observer.OnErrorResume, observer.OnCompleted);

            return Disposable.Combine(
                Listen(Launched.Events, observer.OnNext),
                Listen(Blocked.Events, observer.OnNext),
                Listen(Control.Jump.Events, static edge => jump.Read(edge)),
                Listen(LandingHook.Landed.Events, _ => Reset()));
        }).Share();

    /// <summary>
    /// Clear the attempt and keep the last facing direction so only a real turn
    /// can discard an early press before the next reach check.
    /// </summary>
    internal static void Reset() {
        approach = default;
        jump = default;
        slideStarted = null;
    }

    // Leave an accepted press intact until DoWallJump consumes it.
    internal static bool PrepareReachCheck(HeroController hero, bool gameplay, bool queued) {
        if (!Blocked.HasObservers || queued) return false;
        if (gameplay && !hero.cState.onGround && hero.playerData.hasWalljump) return true;
        Reset();
        return false;
    }

    // TryQueueWallJumpInterrupt tests reach only on a press. Time the approach using the
    // same distance and wall-height test, without calling a method that could queue a jump.
    internal static void CheckReach(HeroController hero, int chainStepsLeft, double now) {
        jump.QueuedAt = null;
        if (!hero.playerData.hasBrolly && Availability.CloaklessQueue != true) return;
        if (facingRight != hero.cState.facingRight) {
            facingRight = hero.cState.facingRight;
            approach = default;
        }

        bool canChain = hero.wallLocked || chainStepsLeft > 0 || Mathf.Abs(hero.move_input) > Mathf.Epsilon;
        bool eligible = canChain && !hero.dashingDown && !hero.cState.touchingNonSlider;
        if (!eligible) {
            approach.Reached = null;
            approach.LeftReach = null;
        } else if (hero.IsFacingNearWall(facingRight, hero.WALLJUMP_BROLLY_RAY_LENGTH, Color.green)) {
            approach.Reached ??= new InputSample(now);
            approach.LeftReach = null;
        } else if (approach.Reached.HasValue) {
            approach.LeftReach = now;
            approach.Reached = null;
        }

        if (approach.EarlyPress is not { } press) return;
        if (now - press.Time > MissWindow) Blocked.Raise(press);
        else if (approach.Reached.HasValue) Blocked.Raise(press with { OutsideReach = GameTime.FromSeconds(press.Time - now) });
        else return;
        approach.EarlyPress = null;
    }

    [HarmonyPatch]
    private static class Patches {
        // The input handler asks for contact. Queued and forced launches pass false and force contact later.
        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "CanWallJump", typeof(bool))]
        private static void AfterContactCheck(bool mustBeNearWall, bool __result, bool __runOriginal) =>
            jump.DirectTick = __runOriginal && __result && mustBeNearWall && Launched.HasObservers
                ? InputManager.CurrentTick : null;

        // Both callers have already found a wall. The same press can check contact and then the queue.
        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "CanChainWallJumps")]
        private static void AfterWallCheck(HeroController __instance, InputHandler ___inputHandler,
            bool __result, bool __runOriginal) {
            if (__runOriginal && !__result) ReportBlocked(__instance, ___inputHandler);
        }

        private static void ReportBlocked(HeroController hero, InputHandler input) {
            if (!Blocked.HasObservers || !hero.acceptingInput || hero.cState.onGround) return;
            var actions = input?.inputActions;
            if (actions is null || !Control.Jump.Resolve(actions).WasPressed || jump.LastBlockedTick == actions.UpdateTick) return;
            jump.LastBlockedTick = actions.UpdateTick;
            Blocked.Raise(new WallJumpBlocked(Time.timeAsDouble, hero.dashingDown, Control.Move.IsHeld(actions)) {
                NonSlider = hero.cState.touchingNonSlider
            });
        }

        // The game retries BeginWallSlide while already sliding. CanWallJump accepts
        // the slide itself even when the separate contact flag is no longer set.
        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "BeginWallSlide")]
        private static void BeforeSlide(HeroController __instance, out bool __state) =>
            __state = Blocked.HasObservers && !__instance.cState.wallSliding;

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "BeginWallSlide")]
        private static void AfterSlide(HeroController __instance, bool __state, bool __runOriginal) {
            if (__state && __runOriginal && __instance.cState.wallSliding)
                slideStarted = new InputSample(Time.timeAsDouble);
        }

        // TryQueueWallJumpInterrupt also returns true for an existing queue.
        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "TryQueueWallJumpInterrupt")]
        private static void BeforeQueue(bool ___queuedWallJumpInterrupt, out bool __state) =>
            __state = Blocked.HasObservers && !___queuedWallJumpInterrupt;

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "TryQueueWallJumpInterrupt")]
        private static void AfterQueue(HeroController __instance, InputHandler ___inputHandler,
            bool __state, bool ___queuedWallJumpInterrupt, bool __result, bool __runOriginal) {
            if (!__runOriginal || !Blocked.HasObservers) return;
            if (__state && ___queuedWallJumpInterrupt) {
                jump.QueuedAt = new InputSample(Time.timeAsDouble);
                approach.EarlyPress = null;
                if (jump.Repress?.InputTick != InputManager.CurrentTick) jump.Repress = null;
            }

            // A non-slider can reject the queue before the chain check. A failed ray alone is ambiguous.
            if (__result || !__instance.playerData.hasWalljump) return;
            if (__instance.cState.touchingNonSlider) ReportBlocked(__instance, ___inputHandler);
            else CheckDistance(__instance, ___inputHandler);
        }

        // Once the native test has failed, one longer ray distinguishes a nearby wall from open air.
        private static void CheckDistance(HeroController hero, InputHandler input) {
            var actions = input?.inputActions;
            if (hero.cState.onGround || actions == null || !Control.Jump.Resolve(actions).WasPressed ||
                jump.LastBlockedTick == actions.UpdateTick || !hero.playerData.hasBrolly && Availability.CloaklessQueue != true)
                return;
            jump.LastBlockedTick = actions.UpdateTick;
            var press = new WallJumpBlocked(Time.timeAsDouble, hero.dashingDown, Control.Move.IsHeld(actions));
            if (hero.cState.facingRight == facingRight && approach.LeftReach is { } closed &&
                press.Time - closed is >= 0 and <= MissWindow) {
                Blocked.Raise(press with { OutsideReach = GameTime.FromSeconds(press.Time - closed) });
                return;
            }
            const int wallLayers = 8448;
            float range = hero.WALLJUMP_BROLLY_RAY_LENGTH;
            var facing = hero.cState.facingRight ? Vector2.right : Vector2.left;
            if (!Helper.IsRayHittingNoTriggers(((Component)hero).transform.position, facing, range + 3, wallLayers, out var hit))
                return;
            if (NonSlider.TryGetNonSlider(hit.collider, out var wall) && wall.IsActive) {
                if (hit.distance <= range) Blocked.Raise(press with { NonSlider = true });
            } else if (hit.distance <= range) Blocked.Raise(press with { TooShort = true });
            else if (hero.IsFacingNearWall(hero.cState.facingRight, range + 3, Color.green))
                approach.EarlyPress = press with { Distance = hit.distance - range };
        }

        // DoWallJump clears the queue and cancels the slide before launching Hornet.
        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "DoWallJump")]
        private static void BeforeWallJump(HeroController __instance, bool ___queuedWallJumpInterrupt, out WallJump? __state) {
            __state = null;
            if (!Launched.HasObservers) return;

            var now = Time.timeAsDouble;
            bool sliding = __instance.cState.wallSliding;
            bool queued = ___queuedWallJumpInterrupt;
            var tick = InputManager.CurrentTick;
            bool direct = !queued && jump.DirectTick == tick;
            var accepted = queued ? jump.QueuedAt : null;
            var press = accepted ?? new InputSample(now);
            var ready = (direct || accepted.HasValue) && approach.Reached?.Time <= press.Time ? approach.Reached : null;
            var slide = (direct || accepted.HasValue) && sliding && slideStarted?.Time <= press.Time ? slideStarted : null;
            jump.DirectTick = null;
            __state = new WallJump(now, tick, queued, sliding) {
                ContactJump = direct && (!sliding || press.Time - ready?.Time < ContactWindow),
                QueuedAt = accepted,
                SlideStarted = slide,
                Repress = accepted.HasValue || direct && jump.Repress?.InputTick == tick ? jump.Repress : null,
                InputDelay = ready is { } start ? GameTime.FromSeconds(press.Time - start.Time) : null,
                InputDelayFrames = press.Frame - ready?.Frame
            };
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "DoWallJump")]
        private static void AfterWallJump(WallJump? __state, bool __runOriginal) {
            if (!__runOriginal || __state is null) return;
            Reset();
            Launched.Raise(__state);
        }
    }
}
