using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Movement;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class ClawlineCombo {
    internal static readonly Pattern<(Game.Clawline Launch, Game.Dash Dash, Game.Slash Slash)> Sequence = (
        from exit in ClawlineDash.Downward
        from slash in AirDashSlash.FollowUp(Slash) with {
            Missing = new Correction("No swing after the down dash.", "Slash horizontally after the dash.")
        }
        select (exit.Launch, exit.Dash, Slash: slash)
    ) with {
        Feedback = combo => AirDashSlash.HorizontalSwing(combo.Dash, combo.Slash)
    };

    internal static readonly Technique Definition = new(
        "clawline-combo", "Clawline combo", Category.Combat, "Clawline", "prompt_hornet_needle_throw",
        [new(Sequence)],
        "Follow Clawline with a downward dash and needle attack.",
        "Attack as soon as the down dash releases control.") {
        Name = "Clawline Combos",
        DefaultMarginMs = 60f,
        Resources = [
            CombatGuide("clawline-combos"),
            CombatClip("Lace 2", "clawline-combo.gif"),
        ]
    };
}
