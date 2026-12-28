using System;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(InputHandler), nameof(InputHandler.GetWasButtonPressedQueued))]
internal static class AirSprintSlashHook {
    // Sprint only polls the attack queue once its own Attack Ready flag is set.
    // CanAttack still checks the old swing's cooldown, which Sprint can bypass.
    [HarmonyPostfix]
    private static void AfterQueueCheck(HeroActionButton heroAction, bool consume, bool __result, bool __runOriginal) {
        if (!__runOriginal || heroAction != HeroActionButton.ATTACK || !consume || !Control.Attack.Timing.Active) return;
        if (FsmExecutionStack.ExecutingFsm is { ActiveStateName: "Air Sprint L" or "Air Sprint R" or "Air Sprint Loop" } fsm
            && fsm == HeroController.UnsafeInstance?.sprintFSM?.Fsm)
            Control.Attack.Timing.QueueChecked(Time.timeAsDouble, __result);
    }
}

[HarmonyPatch(typeof(HeroController), "Attack", typeof(AttackDirection))]
internal static class SlashHook {
    internal static readonly Hook<Slash> Swung = new();

    private readonly record struct SwingStart(bool Airborne, TimeSpan CooldownSkipped, bool Queued);

    [HarmonyPrefix]
    private static void BeforeAttack(HeroController __instance, float ___wandererDashComboWindowTimer,
        float ___attack_cooldown, bool ___startWithAttack, out SwingStart? __state) {
        __state = null;
        if (!Swung.HasObservers) return;

        // Attack sets the attacking flag even when it redirects to the Wanderer sprint combo.
        if (___wandererDashComboWindowTimer > 0 && __instance.playerData.CurrentCrestID == "Wanderer") return;

        // Sprint can resume control with a queued attack while CanAttack would still reject it.
        // DidAttack overwrites the timer during Attack, so inspect it before the swing.
        bool bypassed = ___attack_cooldown > 0 && ___startWithAttack
            && FsmExecutionStack.ExecutingFsm is { } source && source == __instance.sprintFSM?.Fsm;
        __state = new SwingStart(!__instance.cState.onGround,
            bypassed ? GameTime.FromSeconds(___attack_cooldown) : TimeSpan.Zero,
            ___startWithAttack);
    }

    [HarmonyPostfix]
    private static void AfterAttack(HeroController __instance, AttackDirection attackDir, float ___attack_cooldown,
        SwingStart? __state, bool __runOriginal) {
        if (!__runOriginal || __state is not { } start) return;
        var state = __instance.cState;

        // Downspike anticipation precedes the usual attacking flag.
        if (!state.attacking && !(attackDir == AttackDirection.downward && state.downSpikeAntic)) return;
        var facing = state.facingRight ? Direction.Right : Direction.Left;
        var direction = attackDir switch {
            _ when state.wallSliding || state.wallScrambling => state.facingRight ? Direction.Left : Direction.Right,
            AttackDirection.upward => Direction.Up,
            AttackDirection.downward => Direction.Down,
            _ => facing
        };
        Control.Skill.Timing.Reset();
        Swung.Raise(new Slash(Time.timeAsDouble, InputManager.CurrentTick, direction,
            start.Airborne, state.attackCount, start.CooldownSkipped, state.downSpikeAntic) {
            Facing = facing,
            InputDelay = start.Queued ? TimeSpan.Zero : null,
            Cooldown = ___attack_cooldown > 0 && float.IsFinite(___attack_cooldown)
                ? GameTime.FromSeconds(___attack_cooldown) : null
        });
    }
}
