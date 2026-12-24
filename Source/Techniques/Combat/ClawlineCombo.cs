using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.DashSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class ClawlineCombo {
    internal static void Define(PracticeSession session, Step<Tick> clawline) {
        var claw = session.Combat("clawline-combo", "Clawline combo")
            .Group("Clawline", "prompt_hornet_needle_throw")
            .Name("Clawline Combos")
            .Describe("Follow Clawline with a downward dash and needle attack.")
            .Target("Attack as soon as the down dash releases control.")
            .Resources(
                CombatGuide("clawline-combos"),
                CombatClip("Lace 2", "clawline-combo.gif"))
            .Sequence(timeoutMs: 1200);
        claw.From(clawline)
            .Then(session.Inputs.DownDash)
            .SlashAfterDash(session, SlashDelay, SlashCue)
            .Finish("Clawline combo confirmed");
    }
}
