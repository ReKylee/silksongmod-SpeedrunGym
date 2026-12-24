using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class DashAttackDash {
    internal static void Define(PracticeSession session, Step<DashMove> cancelDash) {
        var cancel = session.Movement("dash-attack-dash", "Dash attack dashing")
            .Group("Dashes", TechniqueIcon.SwiftStep)
            .Name("Dash Attack Dashing")
            .Describe("Release Sprint during the attack so you can dash again as it ends.")
            .Target("Dash as soon as the attack ends.")
            .Resources(
                MovementGuide("dash-attack-dashing"),
                MovementClip("Sprint repress", "dash-attack-dashing.gif"))
            .Sequence(timeoutMs: 1200);
        cancel.From(cancelDash, (cancelDash, [Note("brief pause"), Press(session.Inputs.Dash)]))
            .Time(DashSequences.DashDelay, "Release and repress Sprint sooner.")
            .Finish("Dash attack chained");
    }
}
