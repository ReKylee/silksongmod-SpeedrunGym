using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay.Combat;
using SpeedrunGym.Gameplay.Movement;
using SpeedrunGym.Inputs;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Practice.Sequences;

internal static class DashSequences {
	internal const int ComboWindowMs = 400;
	internal const string SlashCue = "Slash sooner after the dash.";
	internal const string SecondSlashCue = "Swing sooner after the dash.";
	internal static readonly Metric DashDelay = new("Dash");
	internal static readonly Metric SlashDelay = new("Slash");
	internal static readonly Metric SecondSlash = new("Second slash");

	internal static Step<Tick> SprintLeadIn(this Sequence sequence, PracticeSession session) {
		PracticeInputs input = session.Inputs;
		Step<Tick> sprint = sequence.When(input.SprintStarted, Hold(input.Dash));
		sequence.On(input.SprintStopped, _ => {
			if (!sequence.Running) sequence.Cancel();
		});
		return sprint;
	}

	internal static (Step<DashMove> Dash, Step<DashMove> Combo) SprintCancel(this PracticeSession session) {
		PracticeInputs input = session.Inputs;
		Sequence sequence = session.Sequence(1200);
		Step<Tick> sprint = sequence.SprintLeadIn(session);
		sequence.Start(input.SprintAttack, Press(input.Attack)).Do(sprint.Receive).Await(input.Dash.Timing);
		sequence.When(input.Dash.Released, Release(input.Dash)).If(_ => sequence.Running || sequence.Has(sprint));
		sequence.CancelOn(session.Interrupted);
		Step<DashMove> cancel = sequence.Then(input.ForwardDash, Press(input.Dash, "tap"));
		sequence.On(input.Jump.Performed, _ => sequence.Cancel(), Press(input.Jump));
		sequence.On(input.DownDash, _ => sequence.Cancel(), Press(input.Down), With(input.Dash));

		// A sprint hit can lift the hero before the cancel.
		Step<DashMove> combo = session.Sequence().From(cancel)
									  .If(_ => sequence.Delay is not { Milliseconds: > ComboWindowMs });
		return (cancel, combo);
	}

	internal static Step<bool> PogoContact(this PracticeSession session) {
		PracticeInputs input = session.Inputs;
		Sequence sequence = session.Sequence(1200);
		sequence.When(input.Jump.Performed, Press(input.Jump));
		sequence.When(input.Pogo, Press(input.Down), With(input.Attack));
		sequence.CancelOn(session.Interrupted);
		sequence.CancelOn(session.Landed);
		sequence.CancelOn(input.Harpoon.Performed, Press(input.Harpoon));
		return sequence.Start(session.PogoHit, Note("hit"));
	}

	internal static Step<Tick> Clawline(this PracticeSession session) =>
		session.Sequence().Start(session.Inputs.Harpoon.Performed, Press(session.Inputs.Harpoon))
			   .Until(session.Interrupted)
			   .Until(session.Landed);

	internal static Step<Swing> SlashAfterDash(this Step<DashMove> dash,
											   PracticeSession session,
											   Metric metric,
											   string correction,
											   bool? turn = null) {
		PracticeInputs input = session.Inputs;
		Sequence sequence = dash.Sequence;
		bool facing = false;
		if (turn.HasValue) dash.Do(move => facing = move.FacingRight);
		Step<Swing> slash = dash.Await(input.Attack.Timing)
								.Then(input.SideSlash, turn == true
														   ? [Press(input.Move, "turn"), With(input.Attack)]
														   : [Press(input.Attack)])
								.If(MatchesFacing)
								.Time(metric, correction);
		sequence.On(input.VerticalSlash, swing => {
			if (sequence.Has(dash) && !sequence.Has(slash) && MatchesFacing(swing))
				sequence.Report(Verdict.Almost, "Slash horizontally after the dash.", compact: "Slash sideways");
		}, Press(input.Attack));
		return slash;

		bool MatchesFacing(Swing swing) {
			if (!turn.HasValue || swing.FacingRight != facing == turn.Value) return true;
			sequence.Cancel();
			return false;
		}
	}
}
