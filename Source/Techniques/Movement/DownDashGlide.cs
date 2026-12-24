using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique DownDashGlide = new(
        "down-dash-glide", "Down dash glide", Category.Movement, "Pogos", "prompt_hornet_umbrella",
        Watch.None, order: 110,
        variations: [Line([.. PogoThrough, DownDash])],
        description: "Dash down after a pogo hit for a brief burst of speed along the floor.",
        target: "Hit with the pogo, then dash downward.",
        name: "Down Dash Glide (DDG)",
        resources: [
            MovementGuide("down-dash-glide-ddg"),
            MovementClip("Glide between pogos", "ddg.gif"),
            MovementClip("Down dash", "ddg-slow.gif", "Slow motion"),
        ],
        compose: static (play, move) => {
            play.Contacts.Pogo.AfterDash(move, hit => {
                if (!hit.Dash.Downward) return;
                move.Confirm(Mark.Dash);
                move.Complete("Down dash after pogo", new(Measure.Time(Metric.Duration, hit.Elapsed)));
            });
        });
}
