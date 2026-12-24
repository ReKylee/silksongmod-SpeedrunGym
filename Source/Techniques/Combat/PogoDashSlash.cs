using SpeedrunGym.Gameplay.Movement;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.DashSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class PogoDashSlash {
	internal static void Define(PracticeSession session, Step<bool> pogoHit) {
		PracticeInputs input = session.Inputs;
		Technique.Builder slash = session.Combat("pogo-dash-slash", "Pogo dash slash")
										 .Group("Needle", TechniqueIcon.Needle)
										 .Describe("Turn back after passing through the target, or slash forward to chase it.")
										 .Target("Slash horizontally as soon as the dash allows.")
										 .Resources(
													CombatGuide("pogo-dash-slash"),
													CombatClip("Turnaround slash", "pogo-dash-slash.gif"),
													Video(21, 52, "Practice spot"));
		Step<DashMove> dash = session.Sequence(1200).From(pogoHit)
									 .Then(input.ForwardDash, Press(input.Dash));
		slash.Sequence("turnaround", "Turnaround", timeoutMs: 1200).From(dash)
			 .SlashAfterDash(session, SlashDelay, SlashCue, true).Finish("Turnaround slash");
		slash.Sequence("forward", "Forward", timeoutMs: 1200).From(dash)
			 .SlashAfterDash(session, SlashDelay, SlashCue, false).Finish("Forward slash");
	}
}
