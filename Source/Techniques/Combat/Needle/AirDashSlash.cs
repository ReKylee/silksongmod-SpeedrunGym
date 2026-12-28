using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Combat;

internal static class AirDashSlash {
    // A low reset can land before the swing. Only a new action replaces the combo.
    internal static Pattern<Game.Slash> FollowUp(Pattern<Game.Slash> swing) =>
        swing.Until(Dash, Jump, Relaunch, SprintAttack, Casts, Bind, Float);

    internal static readonly Pattern<(Game.Dash Dash, Game.Slash Slash)> Sequence = (
        from dash in ForwardAirDash.Before(Landing)
        from slash in FollowUp(Slash) with {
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
