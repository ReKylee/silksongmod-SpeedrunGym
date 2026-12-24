using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique DashSlashReset = new(
        "dash-slash-reset", "Dash slash into slash", Category.Combat, "Needle", "prompt_nail_art",
        Watch.Dash | Watch.Attack, order: 20,
        variations: [Line([.. SprintAttack, .. DashCancel, EndSlash.On(Mark.Attack, Metric.SecondSlash)])],
        description: "Cancel a sprint attack with a ground dash, then swing sideways. Swing early to stay in place or wait a beat to lunge forward.",
        target: "Time the second swing for the distance you need.", timing: new(60), aliases: "Dash attack reset",
        resources: [Video(27, 32)],
        compose: static (play, move) => {
            var slash = move.Chain(400);
            play.Cancels.AfterCancel(slash, times => move.RecordOutcome("Both swings registered", times));
        });
}
