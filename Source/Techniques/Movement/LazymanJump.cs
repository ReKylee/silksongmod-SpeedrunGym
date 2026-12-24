using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.JumpSequences;

namespace SpeedrunGym.Techniques.Movement;

internal static class LazymanJump {
    internal static void Define(PracticeSession session, Step<Tick> dip) {
        var input = session.Inputs;
        var sprint = session.Sprints;
        var lazy = session.Movement("lazyman-jump", "Lazyman jump")
            .Group("Jumps", TechniqueIcon.SwiftStep)
            .Name("Lazyman Jumps")
            .Describe("Keep Jump held as Hornet dips. A Lazyman jump rises about 0.3 units higher than a normal jump.")
            .Target("Keep Jump held until takeoff.")
            .Resources(
                StepGuide,
                MovementClip("Hold through the peck", "lazyman-slow.gif", "Slow motion"),
                StepComparison)
            .Sequence();

        lazy.From(dip)
            .Until(sprint.DipReleased)
            .Then(sprint.SprintLaunch, Press(input.Jump, "buffer and hold"))
            .If(launch => launch.Held && launch.Buffered)
            .Then(sprint.HeldPeak)
            .Collect(peak => new Measurement(HeightGain, peak.Extra))
            .Finish("Jump held");
    }
}
