using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.JumpSequences;

namespace SpeedrunGym.Techniques.InputTiming;

internal static class WallCling {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var wall = session.Walls;
        var cling = session.InputTiming("wall-cling", "Wall cling")
            .Group("Jump inputs", "Wall_Jump_Prompt")
            .Describe("Cling time runs from wall contact to your Jump press. After the climb, the card also shows your Jump repress and rise when measured.")
            .Target("Press Jump as soon as Hornet clings to the wall.")
            .Margin(80)
            .Route(requires: Ability.WallJump);
        cling.Entry!.Timing.Require(Metric.WallCling, "Press Jump sooner after clinging.");

        cling.When(wall.WallContact, Press(input.Move, "toward wall"))
            .Until(wall.WallLost)
            .When(wall.ClingStarted, Note("cling"))
            .When(wall.Launched, Press(input.Jump))
            .If(jump => jump.Cling.HasValue)
            .Do(_ => cling.Confirm());
        cling.On(wall.WallPeak, peak => {
            if (peak.Launch.Cling is not { } duration) return;
            cling.Record("Walljump on time", new(Measure.Time(Metric.WallCling, duration),
                Measure.Time(Metric.Repress, peak.Launch.Repress), Measure.WallRise(peak.Rise)));
        });
    }
}
