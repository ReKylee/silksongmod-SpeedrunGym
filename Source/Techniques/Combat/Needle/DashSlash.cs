using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Combat;

internal static class DashSlash {
    // A second dash changes the reference for both direction and swing delay.
    internal static readonly Pattern<Game.Slash> Swing = Slash with { ExpiresOn = Dash };

    internal static readonly Pattern<(Game.Dash Dash, Game.Slash Slash)> Air = (
        from dash in ForwardAirDash with { ExpiresOn = Landing }
        from slash in Swing with {
            Missing = new Correction("No swing after the air dash.", "Attack again after the dash.")
        }
        select (dash, slash)
    ) with {
        Feedback = move => Describe(move.dash, move.slash)
    };

    private static Feedback[] Describe(Game.Dash dash, Game.Slash slash) {
        var interval = Delay(dash, slash, "Final slash delay", "Slash sooner after the air dash.", "Air dash to swing");
        return slash.CooldownSkipped > TimeSpan.Zero
            ? [interval, new Duration("Attack cooldown skipped", slash.CooldownSkipped)]
            : [interval];
    }

    private static readonly Correction VerticalSlash =
        new("You slashed vertically.", "Slash horizontally after the dash.");

    internal static Feedback[] HorizontalSwing(Game.Dash dash, Game.Slash slash) {
        var timing = Delay(dash, slash, "Slash delay", "Attack sooner after the dash.", "Dash to swing");
        return slash.Direction.IsHorizontal ? [timing] : [timing, VerticalSlash];
    }
}
