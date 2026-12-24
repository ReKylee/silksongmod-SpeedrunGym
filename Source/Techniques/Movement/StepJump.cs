using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique StepJump = new(
        "stepjump", "Stepjump", Category.Movement, "Jumps", "prompt_swiftstep",
        Watch.Jump | Watch.Dash, order: 70,
        variations: [Line([.. StepStart,
            At(Mark.Buffer, Buffer(Control.Jump)),
            At(Mark.ReleaseJump, Release(Control.Jump, "during peck")), At(Mark.Finish, Hold(Control.Jump))])],
        description: "Release Jump as Hornet dips, then press and hold it again. A good Stepjump rises about 0.6 units higher than a normal jump.",
        target: "Press Jump again on the next input frame.",
        timing: new(80, [Metric.Repress]), name: "Stepjumps",
        resources: [
            MovementGuide("stepjumps--lazyman-jumps"),
            MovementClip("Jump repress", "stepjump-slow.gif", "Slow motion"),
            MovementClip("Height comparison", "stepjump-comparison.mp4"),
        ],
        compose: static (play, move) => {
            var sprint = play.Sprints;
            sprint.Configuring += () => sprint.ReadRepress |= move.Active;
            sprint.Dashed += () => move.Confirm(Mark.Dash);
            sprint.Released += () => move.Confirm(Mark.ReleaseDash);
            sprint.Buffered += () => move.Confirm(Mark.Buffer);
            sprint.Cancelled += move.Cancel;
            sprint.JumpReleased += () => {
                if (sprint.Anticipating) move.Confirm(Mark.ReleaseJump);
            };
            sprint.Peaked += peak => {
                if (!sprint.Rejump) return;
                sprint.Reported |= move.Tracked;
                var data = new Measurements(Measure.Time(Metric.Repress, sprint.Delay),
                    new Measure(Metric.HeightGain, peak.Extra), Measure.Time(Metric.Gap, sprint.Gap));
                if (sprint.Broken || !peak.Held)
                    move.Report(Verdict.Almost, "Keep Jump held after the repress.", data);
                else if (sprint.Uncertain) move.Report(Verdict.Observed, "Jump input reset", data);
                else if (!peak.Gained) {
                    move.Confirm(Mark.Finish);
                    move.Report(Verdict.Observed, "No extra height", data);
                }
                else move.Complete("Jump repressed and held", data);
            };
        });
}
