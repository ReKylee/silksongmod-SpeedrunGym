using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Movement;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class DashSlashReset {
    internal static readonly Pattern<(Game.SprintAttack Attack, Game.Dash Cancel, Game.Slash Slash)> Sequence = (
        from start in DashNailDash.Opening
        from slash in AirDashSlash.FollowUp(Slash)
        where slash.Within(DashNailDash.AfterCancel, after: start.Cancel)
        select (start.Attack, start.Cancel, Slash: slash)
    ) with {
        Feedback = move => AirDashSlash.HorizontalSwing(move.Cancel, move.Slash)
    };

    internal static readonly Technique Definition = new(
        "dash-slash-reset", "Dash slash into slash", Category.Combat, "Needle", "prompt_nail_art",
        [new(Sequence)],
        "Cancel a sprint attack with a forward dash, then swing sideways. Dash before the sprint attack connects to stay in place or dash afterwards to lunge forward.",
        "Time the dash for the distance you need.") {
        Aliases = "Dash attack reset",
        DefaultMarginMs = 60f,
        Resources = [Video(27, 32)]
    };
}
