using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Gameplay.Movement;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class BrewMovement {
	internal static void Define(PracticeSession session) {
		PracticeInputs input = session.Inputs;
		Sequence brew = session.Movement("brew-movement", "Brew movement")
							   .Group("Tools", TechniqueIcon.FleaBrew)
							   .Name("Flea Brew / Trans-Brews")
							   .Describe("Drink Flea Brew just before a room transition to spend less time standing still.")
							   .Target("Finish the brew before landing.")
							   .DuringTransitions()
							   .Resources(
										  MovementGuide("flea-brew--trans-brews"),
										  MovementClip("Brew during a transition", "trans-brew.gif"))
							   .Sequence(requires: Ability.FleaBrew, timeoutMs: 1200);
		Step<DashMove> dash = brew.When(input.ForwardDash, Press(input.Dash)).If(_ => !brew.Running);
		brew.When(input.Jump.Performed, Press(input.Jump)).If(_ => brew.Has(dash));
		brew.Start(session.Brewing, Press(input.QuickCast, "Brew"));
		Step<Tick> drink = brew.Then(session.Drank, Note("drink"))
							   .Do(_ => brew.Publish(Verdict.Good, "Airborne brew completed", brew.Samples));
		brew.When(input.ForwardDash, Press(input.Dash)).If(_ => brew.Has(drink)).Do(_ => brew.Confirm());
		brew.CancelOn(session.Landed);
	}
}
