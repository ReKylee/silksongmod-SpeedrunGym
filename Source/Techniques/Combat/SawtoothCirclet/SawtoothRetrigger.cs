using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothRetrigger {
    internal readonly record struct Match(Game.CircletEnd Previous, Game.ButtonChange Release, Game.CircletEnd Hit);

    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(1200);

    private static readonly Pattern<Game.CircletEnd> Reopen =
        from next in Circlet
        from hit in SawtoothFloat.Activation with { Prompts = [] }
        where ReferenceEquals(next, hit.Start)
        select hit;

    private static readonly Pattern<(Game.CircletEnd Previous, Game.CircletEnd Hit)> AfterEnd =
        from previous in CircletEnd
        from hit in Reopen
        where hit.Start.Within(Window, after: previous)
        select (previous, hit);

    // The game names the blocking slash. Waiting for it to end gives the actual negative gap.
    private static readonly Pattern<(Game.CircletEnd Previous, Game.CircletEnd Hit)> BeforeEnd =
        from retry in Circlet
        from previous in CircletEnd
        where ReferenceEquals(retry, previous.BlockedRetry?.Start)
        select (previous, previous.BlockedRetry!);

    internal static readonly Pattern<Match> ReleaseDuringSlash = (
        from start in Circlet
        from release in Control.Jump.Released.Before(CircletEnd)
        from pair in (BeforeEnd | AfterEnd) with { Prompts = AfterEnd.Prompts }
        where ReferenceEquals(start, pair.Previous.Start)
        select new Match(pair.Previous, release, pair.Hit)
    ) with { Feedback = Describe };

    internal static readonly Pattern<Match> ReleaseAfterSlash = (
        from end in CircletEnd with { Prompts = [.. Circlet.Prompts, .. CircletEnd.Prompts] }
        from release in Control.Jump.Released.Before(Circlet)
        from hit in Reopen
        where hit.Start.Within(Window, after: end)
        select new Match(end, release, hit)
    ) with { Feedback = Describe };

    private static Feedback[] Describe(Match move) {
        var gap = new Duration("Gap between slashes", move.Previous, move.Hit.Start);
        if (ReferenceEquals(move.Previous.BlockedRetry, move.Hit))
            return [gap, new Correction("Cloak reopened too early.", "Wait for the previous slash to end.")];

        return SawtoothCirclet.Report(move.Hit, timing: gap);
    }

    internal static readonly Technique Definition = new(
        "sawtooth-retrigger", "Circlet retrigger", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        [new(ReleaseDuringSlash, "Release during slash"), new(ReleaseAfterSlash, "Release after slash")],
        "Open the cloak again once the previous slash has ended.",
        "Hit with the second cloak slash.");
}
