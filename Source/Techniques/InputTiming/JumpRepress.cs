using SpeedrunGym.Gameplay.Movement;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.JumpSequences;

namespace SpeedrunGym.Techniques.InputTiming;

internal static class JumpRepress {
	internal static void Define(PracticeSession session) {
		PracticeInputs input = session.Inputs;
		JumpPresses presses = session.Presses;
		Sequence repress = session.InputTiming("jump-repress", "Jump repress")
								  .Group("Jump inputs", TechniqueIcon.DoubleJump)
								  .Describe("Time your next Jump press for the cloak, wings or a walljump. Wall cling already includes this timing.")
								  .Target("Press again on the next input frame.")
								  .Margin(80)
								  .Sequence();

		repress.Start(presses.AirRelease, Release(input.Jump))
			   .Until(presses.ReleaseLost)
			   .Then(presses.Repressed, Press(input.Jump))
			   .Time(Repress, press => press.Delay, RepressCue)
			   .Collect(press => Measurement.Time(Composition.ReleaseGap, press.Gap))
			   .Do(press => repress.Complete("Jump repressed on time", merged: press.Merged));
	}
}
