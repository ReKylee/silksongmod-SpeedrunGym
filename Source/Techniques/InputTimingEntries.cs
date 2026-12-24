using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal static class InputTimingEntries {
    internal static readonly Definition[] Items = [
        new(Technique.SprintJump, "sprint-height", "Sprint jump height", Category.InputTiming, "Jump inputs", "prompt_swiftstep",
            [Line(Sprint, At(Mark.Jump, Hold(Control.Jump)), At(Mark.Finish, Cue("reach full height")))],
            "Hold Jump until Hornet stops gaining height.",
            "Match the height of a full sprint jump."),

        new(Technique.WallCling, "wall-cling", "Wall cling", Category.InputTiming, "Jump inputs", "Wall_Jump_Prompt",
            [Line(At(Mark.Move, Press(Control.Move, "toward wall")), At(Mark.Cling, Cue("cling")), At(Mark.Finish, Press(Control.Jump)))],
            "Cling time runs from wall contact to your Jump press. After the climb, the card also shows your Jump repress and rise when measured.",
            "Press Jump as soon as Hornet clings to the wall.", timing: new(80, [Metric.WallCling])),

        new(Technique.JumpRepress, "jump-repress", "Jump repress", Category.InputTiming, "Jump inputs", "Hornet_Double_Jump_Prompt",
            [Line(At(Mark.ReleaseJump, Release(Control.Jump)), At(Mark.Finish, Press(Control.Jump)))],
            "Time your next Jump press for the cloak, wings or a walljump. Wall cling already includes this timing.",
            "Press again on the next input frame.", timing: new(80, [Metric.Repress])),

        new(Technique.SpearDirection, "spear-direction", "Silkspear direction", Category.InputTiming, "Skill inputs", "Silk Spear",
            [Line(At(Mark.Ready, Cue("pogo or dash attack")), Together(Mark.Direction, Release(Control.Up), Release(Control.Down)), Cast)],
            "Holding Up or Down can select a tool and delay Silkspear, even with an empty tool slot.",
            "Cast Silkspear without holding Up or Down."),
    ];
}
