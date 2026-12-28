using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Movement;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class DashSlashReset {
    internal static readonly Pattern<(Game.SprintAttack Attack, Game.Dash Cancel, Game.Slash Slash)> Sequence = (
        from start in DashNailDash.Opening
        from slash in Slash.Before(Jump)
        where slash.Within(DashNailDash.AfterCancel, after: start.Cancel)
        select (start.Attack, start.Cancel, Slash: slash)
    ) with {
        Feedback = move => AirDashSlash.HorizontalSwing(move.Cancel, move.Slash)
    };

    internal static readonly Technique Definition = new(
        "dash-slash-reset", "Dash slash into slash", Category.Combat, "Needle", "prompt_nail_art",
        [new(Sequence)],
        "Cancel a sprint attack with a ground dash, then swing sideways. Swing early to stay in place or wait a beat to lunge forward.",
        "Time the second swing for the distance you need.") {
        Aliases = "Dash attack reset",
        DefaultMarginMs = 60f,
        Resources = [Video(27, 32)]
    };
}
