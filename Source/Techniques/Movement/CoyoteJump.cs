using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique CoyoteJump = new(
        "coyote-jump", "Coyote jump", Category.Movement, "Jumps", "Hornet_Double_Jump_Prompt",
        Watch.Jump, order: 50,
        variations: [Line(Dash,
            At(Mark.Buffer, Buffer(Control.Jump)), At(Mark.Finish, Cue("leave the ledge")))],
        description: "Buffer Jump near the edge to take off farther across the gap.",
        target: "Leave the ledge before the ground jump starts.",
        name: "Coyote Jumps",
        resources: [
            MovementGuide("coyote-jumps"),
            MovementClip("Ledge jump", "coyote-jump.gif"),
            MovementClip("Takeoff", "coyote-jump-slow.gif", "Slow motion"),
        ],
        compose: static (play, move) => {
            var ledge = play.Jumps.Ledge;
            play.Jumps.Configuring += () => ledge.Enabled |= move.Active;
            ledge.Dashed += () => move.Confirm(Mark.Dash);
            ledge.Buffered += () => move.Confirm(Mark.Buffer);
            ledge.Cancelled += move.Cancel;
            ledge.Launched += window => move.Report(Verdict.Good, "Coyote jump confirmed",
                new(Measure.Time(Metric.CoyoteWindow, window)));
            ledge.Missed += (buffered, late) => move.Report(Verdict.Missed, buffered
                ? "Start the dash farther from the edge." : "Press Jump sooner.", new(Measure.Time(Metric.Coyote, late)));
        });
}
