using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay.Movement;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class TransitionDash {
	internal static void Define(PracticeSession session) {
		PracticeInputs input = session.Inputs;
		Sequence entry = session.Movement("transition-dash", "Transition dash")
								.Group("Dashes", TechniqueIcon.SwiftStep)
								.Describe("Release Sprint as you leave through the side of a room. Press it again as the next room opens.")
								.Target("Dash as soon as control returns.")
								.Aliases("Dash out of transitions")
								.DuringTransitions()
								.Resources(Video(26, 38))
								.Sequence(timeoutMs: 1200);
		Control<DashMove> dash = input.Dash;
		Step<bool> carried = entry.When(session.Entered, Hold(input.Dash)).If(sprinting => sprinting);
		Step<bool> entered = entry.Start(session.Entered, Note("room edge")).Await(input.Dash.Timing);
		Step<Tick> released = entry.During(dash.Released, Release(dash));
		entered.Do(sprinting => {
			if (sprinting && !dash.Held) released.Receive(entry.Now);
		});
		entry.Then(input.Dash.Performed, Press(input.Dash)).If(dash => dash.Grounded)
			 .Time(DashSequences.DashDelay, "Press Dash sooner as the room opens.")
			 .Do(_ => {
				 if (entry.Delay is { Milliseconds: > 400 }) Miss();
				 else entry.Complete("Dashed on entry");
			 });
		entry.CancelOn(input.Jump.Performed, Press(input.Jump));
		entry.CancelOn(input.Attack.Performed, Press(input.Attack));
		entry.CancelOn(session.Interrupted);
		entry.TimedOut = Miss;

		void Miss() {
			if (entry.Has(carried) && !entry.Has(released) && dash.Held)
				entry.Report(Verdict.Missed, "Release Sprint in the doorway, then dash.");
			else entry.Cancel();
		}
	}
}
