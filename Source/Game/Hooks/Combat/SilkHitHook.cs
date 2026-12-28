using HarmonyLib;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.SilkGain), typeof(HitInstance))]
internal static class SilkHitHook {
    internal static readonly Hook<SilkHit> Hit = new();

    internal static bool FullSpool(PlayerData data) => data.silk >= data.CurrentSilkMax && data.silk >= data.SilkSkillCost;

    // Sample before AddSilk. The hit that fills the spool still earned its silk.
    [HarmonyPrefix]
    private static void BeforeGain(HeroController __instance, in HitInstance hitInstance, bool __runOriginal) {
        if (!__runOriginal || !Hit.HasObservers) return;
        if (hitInstance.SilkGeneration != HitSilkGeneration.Full
            && !(hitInstance.SilkGeneration == HitSilkGeneration.FirstHit && hitInstance.IsFirstHit)) return;

        bool equipped = HasSkill(AttackToolBinding.Neutral) || HasSkill(AttackToolBinding.Up) || HasSkill(AttackToolBinding.Down);
        Hit.Raise(new SilkHit(Time.timeAsDouble, FullSpool(__instance.playerData), equipped));
    }

    private static bool HasSkill(AttackToolBinding binding) {
        var tool = ToolItemManager.GetBoundAttackTool(binding, ToolEquippedReadSource.Active);
        return tool && tool!.Type == ToolItemType.Skill;
    }
}
