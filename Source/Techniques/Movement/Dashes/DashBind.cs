using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class DashBind {
    internal static readonly Pattern<(Game.Dash Dash, Game.Bind Bind)> Sequence = (
        from dash in ForwardAirDash
        where !dash.Binding
        from bind in Bind.Before(Landing, Jump, Relaunch, Attack)
        where bind.Airborne
        select (dash, bind)
    ) with {
        Feedback = move => [new Duration("Air dash to Bind", move.dash, move.bind)]
    };

    internal static readonly Technique Definition = new(
        "dash-bind", "Dash bind", Category.Movement, "Dashes", "prompt_silkheart",
        [new(Sequence)],
        "Bind just after an air dash to keep moving forward without losing height.",
        "Start binding after the dash while still airborne.") {
        Name = "Dash Bind Stalling",
        Resources = [
            MovementGuide("dash-bind-stalling"),
            MovementClip("Coyote jump into bind", "bind-dash-stalling.gif"),
        ]
    };
}
