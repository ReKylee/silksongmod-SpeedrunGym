using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(TakeSilk), nameof(TakeSilk.OnEnter))]
internal static class CastHook {
    internal static readonly Hook<Cast> SkillCast = new();

    [HarmonyPrefix]
    private static void BeforeCost(TakeSilk __instance, out Cast? __state) {
        __state = null;
        if (!SkillCast.HasObservers || __instance.amount.Name != "Skill Cost") return;
        var hero = HeroController.UnsafeInstance;
        if (!hero || __instance.Fsm != hero.silkSpecialFSM?.Fsm) return;

        // Thread Storm loops through its opening state for each additional charge.
        Skill? skill = __instance.State.Name switch {
            "Start Throw" => Skill.Silkspear,
            "A Sphere Start" when __instance.Fsm.PreviousActiveState?.Name != "A Sphere Repeat" => Skill.ThreadStorm,
            "Silk Charge Begin" => Skill.Sharpdart,
            "BossNeedle Cast" => Skill.PaleNails,
            "Parry Start" => Skill.CrossStitch,
            "Silk Bomb Start" => Skill.RuneRage,
            _ => null
        };

        if (skill is { } selected)
            __state = new Cast(Time.timeAsDouble, InputManager.CurrentTick, selected, SilkHitHook.FullSpool(hero.playerData));
    }

    [HarmonyPostfix]
    private static void AfterCost(bool __runOriginal, Cast? __state) {
        if (__runOriginal && __state is not null)
            SkillCast.Raise(__state);
    }
}
