using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Movement;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class DashSlashReset {
    internal static readonly Pattern<(Game.SprintAttack Attack, Game.Dash Cancel, Game.Slash Slash)> Sequence = (
        from start in DashNailDash.Opening
        from slash in DashSlash.Swing with { FinishWithin = DashNailDash.AfterCancel }
        select (start.Attack, start.Cancel, Slash: slash)
    ) with {
        Feedback = move => DashSlash.HorizontalSwing(move.Cancel, move.Slash)
    };

    internal static readonly Technique Definition = new(
        "dash-slash-reset", "Dash slash into slash", Category.Combat, "Needle", "prompt_nail_art",
        [new(Sequence)],
        "Cancel a sprint attack with a forward dash, then swing sideways. Dash before the sprint attack connects to stay in place or dash afterwards to lunge forward.",
        "Time the dash for the distance you need.") {
        Aliases = "Dash attack reset",
        DefaultMarginMs = Pattern.DefaultMarginMs,
        Resources = [Video(27, 32)]
    };
}
