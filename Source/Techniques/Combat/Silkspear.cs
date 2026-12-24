using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.SpearSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class Silkspear {
    internal static void Define(SpearSequences spear) {
        var casts = spear.Session.Spear;
        var release = spear.Session.Combat("spear-cancel", "Silkspear execution")
            .Group(GroupName, Icon)
            .Name("Silkspear release")
            .Describe("Let the spear leave Hornet's hand before cancelling the cast.")
            .Target("Finish the throw without interruption.")
            .Aliases("Spear Combat")
            .Sequence();

        release.From(spear.Cast)
            .Then(casts.Released, Note("spear released"));
        release.On(casts.CastEnded, cast => spear.Resolve(release, cast, SkillMatch.Basic, "Spear released"));
    }
}
