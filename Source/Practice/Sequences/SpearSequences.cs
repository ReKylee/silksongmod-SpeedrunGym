using SpeedrunGym.Gameplay;
using SpeedrunGym.Gameplay.Skills;
using SpeedrunGym.Inputs;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Practice.Sequences;

internal sealed class SpearSequences {
	internal const string GroupName = "Silkspear";
	private const string Interrupted = "Let the spear release before cancelling.";
	private static readonly Metric CastDelay = new("Cast");
	private static readonly Metric CastDirection = new("Movement at cast", "Neutral", "Move held");
	internal static readonly TechniqueIcon Icon = new("Silk Spear", true);

	internal SpearSequences(PracticeSession session) {
		Session = session;
		Cast = session.Sequence(requires: Ability.Silkspear)
					  .Start(session.Spear.CastStarted, Press(Session.Inputs.QuickCast));
		session.Spear.CastEnded.Settled += Result.Publish;
		session.Spear.CastBufferExpired.Settled += Result.Publish;
	}

	internal PracticeSession Session { get; }
	internal Step<SpearCast> Cast { get; }
	internal SkillResult Result { get; } = new();

	internal void Resolve(Sequence sequence, SpearCast cast, SkillMatch rank, string success) {
		if (cast.Released) Result.Offer(sequence, rank, null, success);
		else Result.Offer(sequence, rank, Verdict.Missed, Interrupted);
	}

	internal void FollowUp(Technique.Builder technique, CastOrigin origin) {
		Ability requires = origin == CastOrigin.SprintAttack ? Ability.Silkspear | Ability.Dash : Ability.Silkspear;
		Spear casts = Session.Spear;
		Sequence sequence = Session.Sequence(requires: requires);
		if (origin == CastOrigin.SprintAttack) sequence.SprintLeadIn(Session);
		sequence.On(casts.OpeningCancelled, source => {
			if (source == origin) sequence.CancelBranch();
		});
		Prompt[] prompts = origin == CastOrigin.Pogo
							   ? new[] { Press(Session.Inputs.Down), With(Session.Inputs.Attack) }
							   : [Press(Session.Inputs.Attack)];
		Step<CastOrigin> opening = sequence.Start(casts.CastOpening, prompts).If(source => source == origin);
		Variation(technique.Sequence("low", "Low"), opening, origin, true);
		Variation(technique.Sequence("rising", "Rising"), opening, origin, false);
	}

	private void Variation(Sequence sequence, Step<CastOrigin> opening, CastOrigin origin, bool low) {
		Spear casts = Session.Spear;
		bool afterPogo = origin == CastOrigin.Pogo;
		Prompt move = low ? Release(Session.Inputs.Move) : Hold(Session.Inputs.Move);
		Prompt[] aim = afterPogo ? [Release(Session.Inputs.Down), With(Session.Inputs.Move, move.Cue)] : [move];
		Step<SpearCast> throwStep = sequence.From(opening)
											.When(casts.CastStarted, aim)
											.If(cast => Matches(cast) && cast.Clear == true)
											.Then(casts.CastStarted, Press(Session.Inputs.QuickCast)).If(Matches)
											.Time(CastDelay, cast => cast.Delay, "Cast sooner.")
											.Collect(cast => cast.Neutral.HasValue
																 ? new Measurement(CastDirection, low ? 0 : 1)
																 : null);
		sequence.On(casts.CastEnded, cast => {
			if (cast.Origin != origin) return;
			if (!sequence.Has(throwStep)) sequence.Cancel();
			else if (!cast.Released || !cast.Neutral.HasValue)
				Resolve(sequence, cast, SkillMatch.Combination, "Spear released");
			else
				Result.Offer(sequence, SkillMatch.Combination, null, low
																		 ? cast.Buffered
																			   ? "Low spear buffered"
																			   : "Low spear"
																		 : cast.Buffered
																			 ? "Rising spear buffered"
																			 : "Rising spear");
		});
		sequence.On(casts.CastBufferExpired, source => {
			if (source == origin)
				Result.Offer(sequence, SkillMatch.Combination, Verdict.Missed,
							 "Cast later. The buffer expired.", "Cast later");
		});

		bool Matches(SpearCast cast) => cast.Origin == origin && (cast.Neutral ?? true) == low;
	}
}
