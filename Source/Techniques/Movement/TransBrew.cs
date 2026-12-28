using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class TransBrew {
    private static readonly TimeSpan BrewWindow = TimeSpan.FromMilliseconds(1200);

    // The buff activates partway through the drink. Either half can overlap the room exit.
    private static readonly Pattern<(Game.RoomExit Exit, Game.BrewBurst Burst)> Overlap = (
        from exit in RoomExit
        from burst in BrewBurst
        select (exit, burst)
    ) with {
        Feedback = drink => [new Duration("Buff activated after exit began", drink.exit, drink.burst)]
    } | (
        from burst in BrewBurst
        from exit in RoomExit with { ExpiresOn = BrewEnd }
        select (exit, burst)
    ) with {
        Feedback = drink => [new Duration("Buff activated before exit began", drink.burst, drink.exit)]
    };

    internal static readonly Pattern<(Game.Brew Brew, Game.RoomExit Exit, Game.BrewBurst Burst)> Sequence = (
        from brew in StartBrew
        from drink in Overlap
        select (brew, drink.Exit, drink.Burst)
    ) with {
        Timeout = BrewWindow,
        Feedback = move => [new Duration("Brew start to room exit", move.brew, move.Exit)]
    };

    internal static readonly Technique Definition = new(
        "brew-movement", "Brew movement", Category.Movement, "Tools", "Flea Brew",
        [new(Sequence, followThrough: Dash)],
        "Sprint and jump toward the exit. Start drinking Flea Brew just before you lose control, then press Sprint again.",
        "Time the drink so the animation overlaps the room transition.") {
        Name = "Flea Brew / Trans-Brews",
        Rooms = RoomScope.AcrossExit,
        Resources = [
            MovementGuide("flea-brew--trans-brews"),
            MovementClip("Brew during a transition", "trans-brew.gif"),
        ]
    };
}
