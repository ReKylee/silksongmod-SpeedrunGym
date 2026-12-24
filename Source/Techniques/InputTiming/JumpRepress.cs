using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique JumpRepress = new(
        "jump-repress", "Jump repress", Category.InputTiming, "Jump inputs", "Hornet_Double_Jump_Prompt",
        Watch.Jump, order: 30,
        variations: [Line(At(Mark.ReleaseJump, Release(Control.Jump)), At(Mark.Finish, Press(Control.Jump)))],
        description: "Time your next Jump press for the cloak, wings or a walljump. Wall cling already includes this timing.",
        target: "Press again on the next input frame.", timing: new(80, [Metric.Repress]),
        compose: static (play, move) => {
            var wall = play.Walls;
            wall.Configuring += () => wall.ReadRepress |= move.Active;
            wall.Released += () => move.Confirm(Mark.ReleaseJump);
            wall.ReleaseLost += move.Cancel;
            wall.Repressed += () => move.Confirm(Mark.Finish);
            wall.TookOff += jump => wall.ShowRuler |= jump.Repress.HasValue && move.Tracked;
            wall.RepressMeasured += (delay, gap, merged) => move.RecordOutcome("Jump repressed on time",
                new(Measure.Time(Metric.Repress, delay), Measure.Time(Metric.Gap, gap)), merged: merged);
        });
}
