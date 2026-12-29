using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

/// <summary>
/// Keep both snapshots. Protection can expire between the hit and the horizontal dash.
/// </summary>
internal static class PogoDashThrough {
    internal static readonly Pattern<(Game.PogoHit Hit, Game.Dash Dash)> Pogo = (
        from hit in PogoHit
        from dash in ForwardDash with { ExpiresOn = Landing | Moves.Clawline }
        select (hit, dash)
    ) with {
        Feedback = move => Protection(move.hit.Protected, move.dash.Protected,
            new Duration("Pogo contact to dash", move.hit, move.dash))
    };

    internal static readonly Pattern<(Game.Clawline Launch, Game.ClawlineHit Hit, Game.Dash Dash)> Clawline = (
        from launch in Moves.Clawline
        from hit in ClawlineHit with { ExpiresOn = Landing, FinishWithin = Game.Clawline.TravelWindow }
        from dash in ForwardDash with { ExpiresOn = Landing | PogoHit }
        select (launch, hit, dash)
    ) with {
        Feedback = move => Protection(move.hit.Protected, move.dash.Protected,
            new Duration("Clawline contact to dash", move.hit, move.dash))
    };

    private static Feedback[] Protection(bool atHit, bool atDash, Duration interval) =>
        (atHit, atDash) switch {
            (_, true) => [interval],
            (true, false) => [interval, new Correction("Protection ended before the dash.", "Dash sooner after the hit.")],
            _ => [interval, new Blocked("The hit granted no protection.")]
        };

    internal static readonly Technique Definition = new(
        "pogo-dash-through", "Pogo dash through", TechniqueGroup.Pogos,
        [new(Pogo, "Pogo"), new(Clawline, "Clawline")],
        "Dash through the enemy during the brief protection after a hit.",
        "Dash horizontally as soon as the pogo or Clawline connects.") {
        Icon = "prompt_hornet_needle_throw",
        Name = "Pogo / Clawline Dashing through enemies",
        Aliases = "Dash throughs Harpoon",
        Resources = [
            MovementGuide("pogo--clawline-dashing-through-enemies"),
            MovementClip("Pogo", "pogo-dash-through.gif"),
            MovementClip("Clawline", "clawline-dash-through.gif"),
            Video(26, 53),
        ]
    };
}
