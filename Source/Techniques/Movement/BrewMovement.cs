using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class BrewMovement {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var brew = session.Movement("brew-movement", "Brew movement")
            .Group("Tools", "Flea Brew")
            .Name("Flea Brew / Trans-Brews")
            .Describe("Drink Flea Brew just before a room transition to spend less time standing still.")
            .Target("Finish the brew before landing.")
            .DuringTransitions()
            .Resources(
                MovementGuide("flea-brew--trans-brews"),
                MovementClip("Brew during a transition", "trans-brew.gif"))
            .Sequence(requires: Ability.FleaBrew, timeoutMs: 1200);
        brew.When(input.ForwardDash);
        brew.When(input.Jump.Performed);
        brew.Start(session.Brewing, Press(input.QuickCast, "Brew"));
        brew.Then(session.Drank, Note("drink")).Finish("Airborne brew completed");
        brew.CancelOn(session.Landed);
    }
}
