using System;
using HarmonyLib;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.SetCState), typeof(string), typeof(bool))]
internal static class HeroStateHook {
    internal static readonly Hook<Sprint> SprintStarted = new();

    internal static readonly Hook<Bind> BindStarted = new();

    // PlayMaker can reassert a flag that's already set. Only the rising edge starts an action.
    [HarmonyPrefix]
    private static void BeforeChange(HeroController __instance, string stateName, bool value,
        out Action<HeroControllerStates>? __state) {
        var state = __instance.cState;
        __state = !value ? null : stateName switch {
            nameof(state.isBinding) when BindStarted.HasObservers && !state.isBinding => StartBind,
            nameof(state.isSprinting) when SprintStarted.HasObservers && !state.isSprinting => StartSprint,
            _ => null
        };

        static void StartBind(HeroControllerStates state) {
            if (state.isBinding)
                BindStarted.Raise(new Bind(Time.timeAsDouble, InputManager.CurrentTick, !state.onGround));
        }

        static void StartSprint(HeroControllerStates state) {
            if (!state.isSprinting || state.downSpikeAntic || state.downSpiking) return;
            SprintStarted.Raise(new Sprint(Time.timeAsDouble));
        }
    }

    [HarmonyPostfix]
    private static void AfterChange(HeroController __instance, Action<HeroControllerStates>? __state, bool __runOriginal) {
        if (__runOriginal) __state?.Invoke(__instance.cState);
    }
}
