using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique WallCling = new(
        "wall-cling", "Wall cling", Category.InputTiming, "Jump inputs", "Wall_Jump_Prompt",
        Watch.Jump | Watch.Move, order: 20,
        variations: [Line(At(Mark.Move, Press(Control.Move, "toward wall")), At(Mark.Cling, Cue("cling")), At(Mark.Finish, Press(Control.Jump)))],
        description: "Cling time runs from wall contact to your Jump press. After the climb, the card also shows your Jump repress and rise when measured.",
        target: "Press Jump as soon as Hornet clings to the wall.", timing: new(80, [Metric.WallCling]),
        compose: static (play, move) => {
            var wall = play.Walls;
            wall.Configuring += () => wall.ReadCling |= move.Active;
            wall.IncludeRepress(move);
            wall.PressedWall += () => move.Confirm(Mark.Move);
            wall.StartedCling += () => move.Confirm(Mark.Cling);
            wall.ContactLost += move.Cancel;
            wall.TookOff += jump => {
                if (!jump.Cling.HasValue) return;
                move.Confirm(Mark.Finish);
                if (move.Tracked) wall.MeasureRise(jump);
            };
            wall.Peaked += (jump, height) => {
                if (jump.Cling.HasValue)
                    move.RecordOutcome("Walljump on time", new(Measure.Time(Metric.WallCling, jump.Cling),
                        Measure.Time(Metric.Repress, jump.Repress), Measure.WallRise(height)));
            };
        });
}
