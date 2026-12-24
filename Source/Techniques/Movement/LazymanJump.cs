using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique LazymanJump = new(
        "lazyman-jump", "Lazyman jump", Category.Movement, "Jumps", "prompt_swiftstep",
        Watch.Jump | Watch.Dash, order: 60,
        variations: [Line([.. StepStart,
            At(Mark.Buffer, new Prompt(Control.Jump, Gesture.BufferHold))])],
        description: "Keep Jump held as Hornet dips. A Lazyman jump rises about 0.3 units higher than a normal jump.",
        target: "Keep Jump held until takeoff.",
        name: "Lazyman Jumps",
        resources: [
            MovementGuide("stepjumps--lazyman-jumps"),
            MovementClip("Hold through the peck", "lazyman-slow.gif", "Slow motion"),
            MovementClip("Height comparison", "stepjump-comparison.mp4"),
        ],
        compose: static (play, move) => {
            var sprint = play.Sprints;
            sprint.Configuring += () => sprint.ReadHold |= move.Active;
            sprint.Dashed += () => move.Confirm(Mark.Dash);
            sprint.Released += () => move.Confirm(Mark.ReleaseDash);
            sprint.JumpReleased += move.Cancel;
            sprint.Cancelled += move.Cancel;
            sprint.Launched += held => {
                if (held && sprint.Holding) move.Confirm(Mark.Buffer);
            };
            sprint.Peaked += peak => {
                if (!peak.Held || !sprint.Holding || !peak.Gained) return;
                move.Complete("Jump held", new(new Measure(Metric.HeightGain, peak.Extra)));
                sprint.Reported |= move.Tracked;
            };
        });
}
