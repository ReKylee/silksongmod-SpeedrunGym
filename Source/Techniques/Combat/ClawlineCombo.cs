using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique ClawlineCombo = new(
        "clawline-combo", "Clawline combo", Category.Combat, "Clawline", "prompt_hornet_needle_throw",
        Watch.Attack, order: 50,
        variations: [Line(Clawline, DownDash, EndSlash)],
        description: "Follow Clawline with a downward dash and needle attack.",
        target: "Attack as soon as the down dash releases control.",
        timing: new(60, [Metric.Slash]), name: "Clawline Combos",
        resources: [
            CombatGuide("clawline-combos"),
            CombatClip("Lace 2", "clawline-combo.gif"),
        ],
        compose: static (play, move) => {
            play.Contacts.Clawline.AfterDash(move, hit => {
                if (!hit.Dash.Downward) return;
                move.Confirm(Mark.Dash);
                play.Contacts.FollowSlash(move, hit, static (attempt, delay, _) =>
                    attempt.Complete("Clawline combo confirmed", new(Measure.Time(Metric.Slash, delay))));
            });
        });
}
