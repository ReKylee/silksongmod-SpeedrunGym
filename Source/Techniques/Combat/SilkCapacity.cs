using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Techniques.Combat;

internal static class SilkCapacity {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var silk = session.Combat("silk-capacity", "Silk capacity")
            .Group("Needle", TechniqueIcon.SilkHeart)
            .Describe("When the spool is full, hits give no silk. Cast a Silk Skill before your next hit to make room.")
            .Target("Spend silk before the next hit at full capacity.")
            .Sequence(requires: Ability.Skill, timeoutMs: 800);
        silk.Note("full spool");
        silk.Start(session.SilkSpent, Press(input.QuickCast))
            .Then(input.Attack.Performed, Press(input.Attack)).Do(_ => silk.Confirm());
        silk.On(session.SilkWasted, _ => silk.Report(Verdict.Observed, "Full spool. Cast before the next hit."));
    }
}
