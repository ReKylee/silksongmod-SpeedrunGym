using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.DashSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class DashSlashReset {
    internal static Sequence Define(PracticeSession session, Step<DashMove> cancelDash, Sequence triple) {
        var input = session.Inputs;
        var pair = session.Combat("dash-slash-reset", "Dash slash into slash")
            .Group("Needle", "prompt_nail_art")
            .Describe("Cancel a sprint attack with a ground dash, then swing sideways. Swing early to stay in place or wait a beat to lunge forward.")
            .Target("Time the second swing for the distance you need.")
            .Aliases("Dash attack reset")
            .Resources(Video(27, 32))
            .Sequence(timeoutMs: 1200);
        var second = pair.From(cancelDash)
            .SlashAfterDash(session, SecondSlash, SecondSlashCue, withinMs: 400);
        // Wait for a possible jump beside the swing before scoring the shorter combination.
        second.Do(_ => {
            if (!triple.Tracked || !triple.Running) pair.Complete("Both swings registered");
        });
        pair.CancelOn(input.Jump.Performed);
        pair.TimedOut = () => {
            if (pair.Has(second)) pair.Complete("Both swings registered");
        };
        return pair;
    }
}
