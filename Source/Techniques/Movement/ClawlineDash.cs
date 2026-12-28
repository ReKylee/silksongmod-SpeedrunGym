using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Exit = (SpeedrunGym.Game.Clawline Launch, SpeedrunGym.Game.Dash Dash);

namespace SpeedrunGym.Techniques.Movement;

internal static class ClawlineDash {
    // A second Clawline starts a new attempt. Landing alone can still lead into the dash.
    internal static readonly Pattern<Game.GameAction> Interrupted = Jump | DoubleJump | WallJump | Attack | Bind | Float;

    internal static readonly Pattern<Exit> Sequence = AfterClawline(ForwardDash) with {
        Feedback = move => [Delay(move.Launch, move.Dash, "Dash delay", "Dash sooner.", "Clawline to dash")]
    };
    internal static readonly Pattern<Exit> Downward = AfterClawline(DownDash);

    private static Pattern<Exit> AfterClawline(Pattern<Game.Dash> direction) =>
        from launch in Clawline
        from dash in direction.Before(Interrupted)
        select (launch, dash);

    internal static readonly Technique Definition = new(
        "clawline-dash", "Clawline dash", Category.Movement, "Clawline", "prompt_hornet_needle_throw",
        [new(Sequence, followThrough: PogoDash.Sequence)],
        "Cross flat ground faster by weaving Clawline into your pogo dashes.",
        "Dash as soon as Clawline releases control.") {
        Name = "Clawline Pogo Dashing",
        DefaultMarginMs = 60f,
        Resources = [
            MovementGuide("clawline-pogo-dashing"),
            MovementClip("Full silk", "clawline-pogo-dash.gif"),
            MovementClip("Silk refilling", "clawline-regen-dash.gif"),
        ]
    };
}
