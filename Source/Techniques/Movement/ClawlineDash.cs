using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class ClawlineDash {
    internal static void Define(PracticeSession session, Step<Tick> clawline) {
        var input = session.Inputs;
        var claw = session.Movement("clawline-dash", "Clawline dash")
            .Group("Clawline", TechniqueIcon.Clawline)
            .Name("Clawline Pogo Dashing")
            .Describe("Cross flat ground faster by weaving Clawline into your pogo dashes. Only the first dash is timed.")
            .Target("Dash as soon as Clawline releases control.")
            .Resources(
                MovementGuide("clawline-pogo-dashing"),
                MovementClip("Full silk", "clawline-pogo-dash.gif"),
                MovementClip("Silk refilling", "clawline-regen-dash.gif"))
            .Sequence(timeoutMs: 1200);
        claw.From(clawline).Await(input.Dash.Timing)
            .Until(session.ClawlineHit)
            .Then(input.ForwardDash, Press(input.Dash))
            .Time(DashSequences.DashDelay, "Dash sooner after Clawline.")
            .Finish("Clawline dash confirmed");
        claw.Note("pogo dashes");
        claw.Note("repeat");
    }
}
