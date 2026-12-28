using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class DownDashGlide {
    internal static readonly Pattern<(Game.PogoHit Hit, Game.Dash Dash)> Sequence = (
        from hit in PogoHit
        from dash in DownDash
        select (hit, dash)
    ) with {
        Feedback = move => [new Duration("Pogo contact to down dash", move.hit, move.dash)]
    };

    internal static readonly Technique Definition = new(
        "down-dash-glide", "Down dash glide", Category.Movement, "Pogos", "prompt_hornet_umbrella",
        [new(Sequence)],
        "Dash down after a pogo hit for a brief burst of speed along the floor.",
        "Hit with the pogo, then dash downward.") {
        Name = "Down Dash Glide (DDG)",
        Resources = [
            MovementGuide("down-dash-glide-ddg"),
            MovementClip("Glide between pogos", "ddg.gif"),
            MovementClip("Down dash", "ddg-slow.gif", "Slow motion"),
        ]
    };
}
