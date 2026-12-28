using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class DownDashGlide {
    internal static readonly Pattern<(Game.PogoHit Hit, Game.Dash Dash, Game.DownDashEnd End)> Sequence = (
        from hit in PogoContact
        from dash in DownDash.Before(Landing, Jump, FlightInterrupted)
        from end in DownDashEnd.Before(Dash, Jump, FlightInterrupted)
        select (hit, dash, end)
    ) with {
        Feedback = move => {
            var timing = new Duration("Pogo contact to down dash", move.hit, move.dash);
            return move.end.Glided ? [timing] : [timing, new Blocked("No forward glide. Dash down as the pogo connects near the floor.")];
        }
    };

    internal static readonly Technique Definition = new(
        "down-dash-glide", "Down dash glide", Category.Movement, "Pogos", "prompt_hornet_umbrella",
        [new(Sequence)],
        "Dash down after a pogo hit for a brief burst of speed along the floor.",
        "Pogo an enemy or a background object, then dash downward before landing.") {
        Name = "Down Dash Glide (DDG)",
        Resources = [
            MovementGuide("down-dash-glide-ddg"),
            MovementClip("Glide between pogos", "ddg.gif"),
            MovementClip("Down dash", "ddg-slow.gif", "Slow motion"),
        ]
    };
}
