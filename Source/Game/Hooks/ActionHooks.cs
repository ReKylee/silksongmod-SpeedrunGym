using GlobalEnums;
using HarmonyLib;
using SpeedrunGym.Gameplay;

namespace SpeedrunGym.Game;

[HarmonyPatch(typeof(HeroController)), HarmonyWrapSafe]
internal static class ActionHooks {
    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.LookForQueueInput))]
    private static void ReadQueues(HeroController __instance) {
        if (Runtime.Game is not { Running: true } game) return;
        bool skill = game.Session.Spear.WaitingForCast && game.Session.Spear.CastBufferExpired.Observed;
        bool queued = game.Inputs.TimingActive;
        if (!(skill || queued) || !Runtime.Observing(__instance)) return;
        var now = Runtime.Now;
        if (skill) game.Spear.CheckQueue(__instance, now);
        if (queued) game.Inputs.CheckQueues(__instance, now);
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.HeroDash))]
    private static void BeforeDash(HeroController __instance, out (bool Airborne, float Cooldown) __state) {
        __state = (!__instance.cState.onGround, __instance.attack_cooldown);
        if (Runtime.Observing(__instance)) Runtime.Game?.Inputs.Dash.Timing.Capture(Runtime.Now);
    }

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.HeroDash))]
    private static void Dashed(HeroController __instance, (bool Airborne, float Cooldown) __state) {
        var before = __state;
        if (Runtime.Observing(__instance))
            Runtime.Game?.Inputs.OnDash(__instance, Runtime.Now, before.Airborne, before.Cooldown,
                ContactEvents.Protection(__instance));
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.Attack))]
    private static void BeforeAttack(HeroController __instance, out bool __state) {
        // A thrust relinquishes control and can clear the sprint flag.
        __state = __instance.cState.shuttleCock;
        if (!Runtime.Observing(__instance) || Runtime.Game is not { } game) return;
        var now = Runtime.Now;
        game.Inputs.Attack.Timing.Capture(now);
        game.Inputs.DownAttack.Capture(now);
    }

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.Attack))]
    private static void Attacked(HeroController __instance, AttackDirection attackDir, bool __state) {
        if (!Runtime.Observing(__instance) || Runtime.Game is not { } game) return;
        var state = __instance.cState;
        // Downspikes start in anticipation without setting the normal attacking flag.
        var direction = attackDir switch {
            AttackDirection.normal => Direction.Side,
            AttackDirection.downward => Direction.Down,
            _ => Direction.Up
        };
        if (!state.attacking && !(direction == Direction.Down && state.downSpikeAntic)) return;
        if (direction == Direction.Down) game.Thrusts.DownAttack(__instance, __state);
        game.Inputs.OnAttack(__instance, Runtime.Now, direction);
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.ThrowTool))]
    private static void BeforeThrow(HeroController __instance, bool isAutoThrow, out (int Silk, bool InSkill) __state) {
        __state = default;
        if (isAutoThrow || !Runtime.Observing(__instance) || Runtime.Game is not { } game) return;
        var now = Runtime.Now;
        game.Session.Interrupted.Emit(now);
        game.Spear.BeforeThrow(__instance, now);
        __state = (Silk.BeforeThrow(__instance, game.Session), __instance.cState.isUsingSilkSkill);
    }

    [HarmonyPostfix, HarmonyPatch(nameof(HeroController.ThrowTool))]
    private static void AfterThrow(HeroController __instance, (int Silk, bool InSkill) __state) {
        var before = __state;
        if (before.Silk <= 0 || !Runtime.Observing(__instance)) return;
        if (__instance.playerData.silk < before.Silk || !before.InSkill && __instance.cState.isUsingSilkSkill)
            Runtime.Game?.Session.SilkSpent.Emit(Runtime.Now);
    }

    [HarmonyPrefix, HarmonyPatch(nameof(HeroController.SilkGain), typeof(HitInstance))]
    private static void BeforeSilkGain(HeroController __instance, HitInstance hitInstance) {
        if (Runtime.Observing(__instance) && Runtime.Game is { } game)
            Silk.SilkGain(game.Session, __instance, Runtime.Now, hitInstance);
    }
}

[HarmonyPatch(typeof(HeroControllerStates), nameof(HeroControllerStates.SetState)), HarmonyWrapSafe]
internal static class StateHooks {
    [HarmonyPrefix]
    private static void Before(HeroControllerStates __instance, out (bool Sprint, bool Bind) __state) =>
        __state = (__instance.isSprinting, __instance.isBinding);

    [HarmonyPostfix]
    private static void After(HeroControllerStates __instance, (bool Sprint, bool Bind) __state) {
        var before = __state;
        bool sprintChanged = __instance.isSprinting != before.Sprint;
        bool startedBind = __instance.isBinding && !before.Bind;
        if (!sprintChanged && !startedBind) return;

        var hero = HeroController.UnsafeInstance;
        if (!Runtime.Observing(hero) || hero.cState != __instance) return;
        var inputs = Runtime.Game!.Inputs;
        if (sprintChanged) (__instance.isSprinting ? inputs.SprintStarted : inputs.SprintStopped).Emit(Runtime.Now);
        if (startedBind) inputs.Cast.Performed.Emit(Runtime.Now);
    }
}
