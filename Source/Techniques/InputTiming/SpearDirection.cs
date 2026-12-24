using SpeedrunGym.Gameplay;
using SpeedrunGym.Gameplay.Skills;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.SpearSequences;

namespace SpeedrunGym.Techniques.InputTiming;

internal static class SpearDirection {
	internal static void Define(SpearSequences spear) {
		PracticeInputs input = spear.Session.Inputs;
		Spear casts = spear.Session.Spear;
		Sequence direction = spear.Session.InputTiming("spear-direction", "Silkspear direction")
								  .Group("Skill inputs", Icon)
								  .Describe("Holding Up or Down can select a tool and delay Silkspear, even with an empty tool slot.")
								  .Target("Cast Silkspear without holding Up or Down.")
								  .Sequence(requires: Ability.Silkspear);

		Step<SpearCast> clear = direction.Start(casts.CastOpening, Note("pogo or dash attack"))
										 .Until(casts.OpeningCancelled)
										 .Then(casts.CastStarted, Release(input.Up), With(input.Down, "release"),
											   Press(input.QuickCast))
										 .If(cast => cast.Clear == true);
		direction.On(casts.DirectionRejected, _ =>
						 direction.Report(Verdict.Observed, "Release Up and Down before spearing."));
		direction.On(casts.CastEnded, cast => {
			if (cast.Released && direction.Has(clear))
				spear.Result.Offer(direction, SkillMatch.Input, Verdict.Good, "Up and Down released");
			else direction.Cancel();
		});
	}
}
