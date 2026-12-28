using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Movement;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Strike = (SpeedrunGym.Game.PogoHit Hit, SpeedrunGym.Game.Dash Dash, SpeedrunGym.Game.Slash Slash);

namespace SpeedrunGym.Techniques.Combat;

internal static class PogoDashSlash {
    private static Pattern<Strike> Finish(Pattern<Game.Slash> swing) => (
        from exit in PogoDashThrough.Pogo with { Feedback = null }
        from slash in swing
        select (exit.Hit, exit.Dash, Slash: slash)
    ) with {
        Feedback = hit => DashSlash.HorizontalSwing(hit.Dash, hit.Slash)
    };

    internal static readonly Pattern<Strike> Forward = Finish(DashSlash.Swing).Where(IsForward);
    internal static readonly Pattern<Strike> Turnaround =
        Finish(DashSlash.Swing with { Prompts = TurnSlash.Prompts }).Where(hit => !IsForward(hit));

    private static bool IsForward(Strike hit) =>
        (hit.Slash.Direction.IsHorizontal ? hit.Slash.Direction : hit.Slash.Facing) == hit.Dash.Direction;

    internal static readonly Technique Definition = new(
        "pogo-dash-slash", "Pogo dash slash", Category.Combat, "Needle", "prompt_nail_art",
        [new(Turnaround, "Turnaround"), new(Forward, "Forward")],
        "Turn back after passing through the target, or slash forward to chase it.",
        "Slash horizontally as soon as the dash allows.") {
        DefaultMarginMs = 60f,
        Resources = [
            CombatGuide("pogo-dash-slash"),
            CombatClip("Turnaround slash", "pogo-dash-slash.gif"),
            Video(21, 52, "Practice spot"),
        ]
    };
}
