using HarmonyLib;
using HutongGames.PlayMaker;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), "IncrementAttackCounter")]
internal static class SprintAttackHook {
    internal static readonly Hook<SprintAttack> Attacked = new();

    [HarmonyPostfix]
    private static void AfterAttackStarted(HeroController __instance, bool __runOriginal) {
        if (!__runOriginal || !Attacked.HasObservers) return;

        // Ordinary swings and Clawline also increment the counter.
        if (FsmExecutionStack.ExecutingFsm is not { ActiveStateName: "Start Attack" } source ||
            source != __instance.sprintFSM?.Fsm) return;

        Control.Skill.Timing.Reset();
        Attacked.Raise(new SprintAttack(Time.timeAsDouble, InputManager.CurrentTick));
    }
}
