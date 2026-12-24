using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SprintJump = new(
        "sprint-height", "Sprint jump height", Category.InputTiming, "Jump inputs", "prompt_swiftstep",
        Watch.Jump, order: 10,
        variations: [Line(Sprint, At(Mark.Jump, Hold(Control.Jump)), At(Mark.Finish, Cue("reach full height")))],
        description: "Hold Jump until Hornet stops gaining height.",
        target: "Match the height of a full sprint jump.",
        compose: static (play, move) => {
            var sprint = play.Sprints;
            sprint.Configuring += () => sprint.ReadHeight |= move.Active;
            sprint.Launched += held => {
                move.Confirm(Mark.Sprint);
                if (held) move.Confirm(Mark.Jump);
            };
            sprint.Cancelled += move.Cancel;
            sprint.Peaked += peak => {
                if (!peak.Level || !move.Active) return;
                sprint.Reported |= move.Tracked;
                if (peak.HeldThroughout) move.Confirm(Mark.Finish);
                var (grade, cue) = peak.Gained ? (Verdict.Observed, "Above full height")
                    : !peak.Low ? (Verdict.Good, "Full height")
                    : !peak.HeldThroughout ? (Verdict.Almost, "Hold Jump longer.")
                    : (Verdict.Observed, "Below full height");
                move.RecordOutcome(grade, cue,
                    new(new Measure(Metric.HeightGain, peak.Extra), new Measure(Metric.Peak, peak.Height)));
            };
        });
}
