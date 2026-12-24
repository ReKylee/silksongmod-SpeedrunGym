using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique ClawlineDash = new(
        "clawline-dash", "Clawline dash", Category.Movement, "Clawline", "prompt_hornet_needle_throw",
        Watch.Dash, order: 120,
        variations: [Line(Clawline, EndDash, At(Mark.Ready, Cue("pogo dashes"), Cue("repeat")))],
        description: "Cross flat ground faster by weaving Clawline into your pogo dashes. Only the first dash is timed.",
        target: "Dash as soon as Clawline releases control.",
        timing: new(60, [Metric.Dash]),
        name: "Clawline Pogo Dashing",
        resources: [
            MovementGuide("clawline-pogo-dashing"),
            MovementClip("Full silk", "clawline-pogo-dash.gif"),
            MovementClip("Silk refilling", "clawline-regen-dash.gif"),
        ],
        compose: static (play, move) => {
            play.Contacts.Clawline.AfterDash(move, hit => {
                if (hit.Dash.Downward || hit.Connected) return;
                move.Complete("Clawline dash confirmed", new(Measure.Time(Metric.Dash, hit.Delay)));
            });
        });
}
