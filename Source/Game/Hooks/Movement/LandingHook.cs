using System;
using HarmonyLib;
using UnityEngine;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game.Hooks;

internal static class LandingHook {
    private static (int Hero, int Attack, double Time)? thrustEnd;

    internal static void Reset() => thrustEnd = null;

    [HarmonyPatch]
    private static class Patches {
        // A floor collision finishes the thrust before BackOnGround. A full thrust can end in midair.
        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), typeof(bool))]
        private static void EndThrust(HeroController __instance, bool __runOriginal) {
            var state = __instance.cState;
            if (__runOriginal && Moves.Landing.HasObservers && state.downSpiking && !state.downSpikeBouncing && !state.shuttleCock)
                thrustEnd = (__instance.GetInstanceID(), state.attackCount, Time.timeAsDouble);
        }

        // A buffered takeoff can touch the floor for one physics tick while still
        // jumping. BackOnGround resets jump_steps there, but the ascent continues.
        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), "BackOnGround", typeof(bool))]
        private static void BeforeLanding(HeroController __instance, out bool __state) =>
            __state = Moves.Landing.HasObservers && !__instance.cState.onGround &&
                __instance.cState is not { jumping: true, falling: false };

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "BackOnGround", typeof(bool))]
        private static void AfterLanding(HeroController __instance, float ___move_input, bool __state, bool __runOriginal) {
            if (!__state || !__runOriginal || !__instance.cState.onGround) return;
            double now = Time.timeAsDouble;
            var alignment = Alignment(__instance, now);
            Reset();
            // SetState(grounded) uses this threshold to choose idle or running.
            Moves.Landing.Raise(new Landing(now, Mathf.Abs(___move_input) <= Mathf.Epsilon, alignment));
        }
    }

    private static TimeSpan? Alignment(HeroController hero, double now) {
        if (thrustEnd is not { } end || end.Hero != hero.GetInstanceID() || end.Attack != hero.cState.attackCount ||
            !hero.Config.DownspikeThrusts) return null;

        float elapsed = hero.downSpikeTimer;
        float duration = hero.Config.DownSpikeTime;
        float step = Time.fixedDeltaTime;
        if (!(duration > 0 && step > 0 && duration / step <= 4096 && elapsed >= 0) ||
            !float.IsFinite(step) || !float.IsFinite(elapsed))
            return null;
        if (elapsed > duration) return GameTime.FromSeconds(Math.Max(0, now - end.Time));

        // Downspike applies another physics step even when the timer equals the configured duration.
        float full = elapsed;
        while (full <= duration) full += step;
        return GameTime.FromSeconds(elapsed - full);
    }
}
