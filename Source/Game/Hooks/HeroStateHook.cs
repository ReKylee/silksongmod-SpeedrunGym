using System;
using HarmonyLib;
using InControl;
using UnityEngine;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.SetCState), typeof(string), typeof(bool))]
internal static class HeroStateHook {
    // PlayMaker can reassert a flag that's already set. Only the rising edge starts an action.
    [HarmonyPrefix]
    private static void BeforeChange(HeroController __instance, string stateName, bool value,
        out Action<HeroControllerStates>? __state) {
        var state = __instance.cState;
        __state = !value ? null : stateName switch {
            nameof(state.isHarpoonDashing) when Moves.Clawline.HasObservers && !state.isHarpoonDashing => StartClawline,
            nameof(state.isBinding) when Moves.Bind.HasObservers && !state.isBinding => StartBind,
            nameof(state.umbrellaFloating) when Moves.Float.HasObservers && !state.umbrellaFloating => StartFloat,
            nameof(state.isSprinting) when Moves.Sprint.HasObservers && !state.isSprinting => StartSprint,
            _ => null
        };

        static void StartClawline(HeroControllerStates state) {
            if (state.isHarpoonDashing)
                Moves.Clawline.Raise(new Clawline(Time.timeAsDouble, InputManager.CurrentTick));
        }

        static void StartBind(HeroControllerStates state) {
            if (state.isBinding)
                Moves.Bind.Raise(new Bind(Time.timeAsDouble, InputManager.CurrentTick, !state.onGround));
        }

        static void StartFloat(HeroControllerStates state) {
            if (state.umbrellaFloating)
                Moves.Float.Raise(new Float(Time.timeAsDouble, InputManager.CurrentTick));
        }

        static void StartSprint(HeroControllerStates state) {
            if (!state.isSprinting || state.downSpikeAntic || state.downSpiking) return;
            Moves.Sprint.Raise(new Sprint(Time.timeAsDouble));
        }
    }

    [HarmonyPostfix]
    private static void AfterChange(HeroController __instance, Action<HeroControllerStates>? __state, bool __runOriginal) {
        if (__runOriginal) __state?.Invoke(__instance.cState);
    }
}
