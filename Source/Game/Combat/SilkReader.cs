using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game.Combat;

internal static class SilkReader {
	internal static int BeforeThrow(HeroController hero, PracticeSession session) {
		if (!session.SilkSpent.Observed || !hero.willThrowTool ||
			hero.willThrowTool.Type != ToolItemType.Skill) return 0;
		return FullSpool(hero.playerData) ? hero.playerData.silk : 0;
	}

	internal static void SilkGain(PracticeSession session, HeroController hero, Tick now, HitInstance hit) {
		if (!session.SilkWasted.Tracked || !FullSpool(hero.playerData)) return;
		if (hit.SilkGeneration == HitSilkGeneration.Full ||
			hit is { SilkGeneration: HitSilkGeneration.FirstHit, IsFirstHit: true })
			session.SilkWasted.Emit(now);
	}

	private static bool FullSpool(PlayerData data) =>
		data.silk >= data.CurrentSilkMax && data.silk >= data.SilkSkillCost;
}
