using SpeedrunGym.Gameplay.Skills;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.SpearSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class WallSpear {
	internal static void Define(SpearSequences spear) {
		Spear casts = spear.Session.Spear;
		Sequence wall = spear.Session.Combat("wall-spear", "Wall-cancel spear")
							 .Group(GroupName, Icon)
							 .Name("Wall cancel Spears")
							 .Describe("Aim through the enemy into a nearby wall to bring the spear back sooner.")
							 .Target("Damage the target and shorten the spear's return against the wall.")
							 .Aliases("Wounces Wall bounce spears")
							 .Resources(
										CombatGuide("wall-cancel-spears"),
										CombatClip("Grand Mother Silk", "wall-cancel-spear.gif"),
										Video(22, 44))
							 .Sequence();

		wall.From(spear.Cast, (spear.Cast, [Note("enemy before wall"), .. spear.Cast.Prompts]));
		Step<SpearCast> contact = wall.Then(casts.Contact).If(cast => cast is { Hit: true, Wall: true });
		wall.On(casts.CastEnded, cast => {
			if (!cast.Wall) wall.Cancel();
			else if (wall.Has(contact))
				spear.Result.Offer(wall, SkillMatch.Contact, Verdict.Good, "Wall cancel confirmed");
			else spear.Result.Offer(wall, SkillMatch.Contact, Verdict.Almost, "Line up a target before the wall.");
		});
	}
}
