using HarmonyLib;
using HutongGames.PlayMaker;
using InControl;
using UnityEngine;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), "IncrementAttackCounter")]
internal static class SprintAttackHook {
    [HarmonyPostfix]
    private static void AfterAttackStarted(HeroController __instance, bool __runOriginal) {
        if (!__runOriginal || !Moves.SprintAttack.HasObservers) return;

        // Ordinary swings and Clawline also increment the counter.
        if (FsmExecutionStack.ExecutingFsm is not { ActiveStateName: "Start Attack" } source ||
            source != __instance.sprintFSM?.Fsm) return;

        Moves.SkillTiming.Reset();
        Moves.SprintAttack.Raise(new SprintAttack(Time.timeAsDouble, InputManager.CurrentTick));
    }
}
