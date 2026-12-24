using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class ClawlineCombo {
    internal static void Define(PracticeSession session, Step<Tick> clawline) {
        var input = session.Inputs;
        var claw = session.Combat("clawline-combo", "Clawline combo")
            .Group("Clawline", "prompt_hornet_needle_throw")
            .Name("Clawline Combos")
            .Describe("Follow Clawline with a downward dash and needle attack.")
            .Target("Attack as soon as the down dash releases control.")
            .Resources(
                CombatGuide("clawline-combos"),
                CombatClip("Lace 2", "clawline-combo.gif"))
            .Route(timeoutMs: 1200);
        claw.From(clawline)
            .Then(input.DownDash)
            .SlashAfterDash(session, Metric.Slash, "Slash sooner after the dash.")
            .Finish("Clawline combo confirmed");
    }
}
