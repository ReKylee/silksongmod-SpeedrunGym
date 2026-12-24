using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique DashAttackDash = new(
        "dash-attack-dash", "Dash attack dashing", Category.Movement, "Dashes", "prompt_swiftstep",
        Watch.Dash, order: 140,
        variations: [Line([.. SprintAttack, ReleaseSprint, At(Mark.Ready, Cue("brief pause")), EndDash])],
        description: "Release Sprint during the attack so you can dash again as it ends.",
        target: "Dash as soon as the attack ends.",
        timing: new(60, [Metric.Dash], dashCue: "Release and repress Sprint sooner."),
        name: "Dash Attack Dashing",
        resources: [
            MovementGuide("dash-attack-dashing"),
            MovementClip("Sprint repress", "dash-attack-dashing.gif"),
        ],
        compose: static (play, move) => {
            play.Cancels.AfterSprint(move);
            play.Cancels.GroundDash += delay =>
                move.Complete("Dash attack chained", new(Measure.Time(Metric.Dash, delay)));
        });
}
