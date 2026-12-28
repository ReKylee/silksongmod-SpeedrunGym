using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothRetrigger {
    internal readonly record struct Match(Game.CircletEnd Previous, Game.ButtonChange Release, Game.CircletEnd Hit);

    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(500);

    // The slash that finishes one pair can already have a release for the next.
    // Keep the activation identity so two callbacks in the same frame stay distinct.
    private sealed record Ending(Game.CircletEnd Slash, Game.ButtonChange? Release) : Game.GameEvent(Slash.Time);

    private static readonly Move<Ending> End = new(CircletEnd.Events.WithLatestFrom(
        Control.Jump.Released.Events.WithLatestFrom(Circlet.Events, (release, start) => (start, release))
            .Prepend(value: default),
        (slash, input) => new Ending(slash, ReferenceEquals(input.start, slash.Start) ? input.release : null))
        .Share(), [.. CircletEnd.Prompts]);

    // One end can confirm a successful reopen and the cooldown rejection of its successor.
    private static readonly Move<Ending> Retry = new(End.Events.Where(end => end.Slash.BlockedRetry != null));

    // Check the activation before the pin confirms the cloak. Damage arrives at the end.
    private static readonly Pattern<Game.Circlet> Cloak = Circlet.Where(start => !start.DoubleJump);
    private static readonly Pattern<Game.CircletEnd> Hit = End.Select(end => end.Slash) with { Prompts = [] };

    // If a third slash starts before the second ends, the same callback can
    // confirm the second hit and identify the retry it blocked.
    private static Pattern<Ending> Blocker(Pattern<Ending> confirmation) =>
        from retry in Circlet
        from end in confirmation
        where ReferenceEquals(retry, end.Slash.BlockedRetry?.Start)
        select end;

    private static readonly Pattern<Game.CircletEnd> Reopen =
        from next in Cloak
        from hit in Hit | Blocker(End).Select(end => end.Slash)
        where ReferenceEquals(next, hit.Start)
        select hit;

    private static readonly Pattern<(Ending Previous, Game.CircletEnd Hit)> AfterEnd =
        from previous in End.Where(end => end.Release != null)
        from hit in Reopen | Retry.Select(end => end.Slash.BlockedRetry!)
        where ReferenceEquals(hit, previous.Slash.BlockedRetry) || hit.Start.Within(Window, after: previous.Slash)
        select (previous, hit);

    // The game names the blocking slash. Waiting for it to end gives the actual negative gap.
    private static readonly Pattern<(Ending Previous, Game.CircletEnd Hit)> BeforeEnd =
        from previous in Blocker(Retry)
        select (previous, previous.Slash.BlockedRetry!);

    // Show each opening input on the pin. Later pairs can reuse the release
    // that arrived while the previous pair was still waiting for damage.
    private static readonly Pattern<Match> FirstPair =
        from start in Circlet
        from release in Control.Jump.Released with { ExpiresOn = End }
        from pair in AfterEnd | BeforeEnd
        where ReferenceEquals(start, pair.Previous.Slash.Start)
        select new Match(pair.Previous.Slash, release, pair.Hit);

    private static readonly Pattern<Match> NextPair =
        from pair in AfterEnd
        select new Match(pair.Previous.Slash, pair.Previous.Release!, pair.Hit);

    internal static readonly Pattern<Match> ReleaseDuringSlash = (FirstPair | NextPair) with {
        Feedback = Describe
    };

    internal static readonly Pattern<Match> ReleaseAfterSlash = (
        from end in End.Where(end => end.Release == null || end.Slash.BlockedRetry != null) with {
            Prompts = [.. Circlet.Prompts, .. CircletEnd.Prompts]
        }
        from release in Control.Jump.Released with { ExpiresOn = Circlet }
        from next in Cloak
        where next.Within(Window, after: end.Slash)
        from hit in Hit
        where ReferenceEquals(next, hit.Start)
        select new Match(end.Slash, release, hit)
    ) with { Feedback = Describe };

    private static IReadOnlyList<Feedback> Describe(Match move) {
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
