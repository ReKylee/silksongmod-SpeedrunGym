using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique TripleHit = new(
        "triple-hit", "Triple hit", Category.Combat, "Needle", "prompt_nail_art",
        Watch.Dash | Watch.Attack, order: 30,
        variations: [Line([.. SprintAttack, .. DashCancel,
            Together(Mark.MiddlePair, ShortJump, Press(Control.Attack)).On(Mark.Jump | Mark.Attack, Metric.MiddleSlash),
            At(Mark.AirDash, Press(Control.Dash)).On(Mark.AirDash),
            EndSlash.On(Mark.Attack, Metric.FinalSlash)])],
        description: "Cancel a sprint attack with a dash. Tap Jump just before the second slash, then air dash low and slash sideways.",
        target: "Swing as soon as each dash allows.", timing: new(60), aliases: "Triple hits",
        resources: [Video(28, 37)],
        compose: static (play, move) => {
            var combo = move.Chain(400);
            play.Cancels.AfterCancel(combo, times => move.RecordOutcome("Three swings registered", times, "Triple hit"),
                missing => {
                    string? cue = missing switch {
                        Mark.Jump => "Jump with the second slash.",
                        Mark.Attack when combo.Partial => "Slash sideways as you jump.",
                        Mark.AirDash => "Dash forward in the air.",
                        Mark.Attack => "Slash sideways after the air dash.",
                        _ => null
                    };
                    if (cue != null) move.Report(Verdict.Missed, cue);
                });
        });
}
