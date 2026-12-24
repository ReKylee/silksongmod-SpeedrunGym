using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.JumpSequences;

namespace SpeedrunGym.Techniques.Movement;

internal static class StepJump {
    internal static void Define(PracticeSession session, Step<Tick> dip) {
        var input = session.Inputs;
        var sprint = session.Sprints;
        var step = session.Movement("stepjump", "Stepjump")
            .Group("Jumps", TechniqueIcon.SwiftStep)
            .Name("Stepjumps")
            .Describe("Release Jump as Hornet dips, then press and hold it again. A good Stepjump rises about 0.6 units higher than a normal jump.")
            .Target("Press Jump again on the next input frame.")
            .Margin(80)
            .Resources(
                StepGuide,
                MovementClip("Jump repress", "stepjump-slow.gif", "Slow motion"),
                StepComparison)
            .Sequence();

        step.From(dip)
            .Then(sprint.DipBuffered, Press(input.Jump, "buffer"))
            .Then(sprint.DipReleased, Press(input.Jump, "release during peck"))
            .Then(sprint.DipPeak, Hold(input.Jump))
            .Time(Repress, peak => peak.Delay, RepressCue)
            .Collect(peak => new Measurement(HeightGain, peak.Extra))
            .Collect(peak => Measurement.Time(Composition.ReleaseGap, peak.Gap))
            .Do(peak => {
                if (peak.Broken || !peak.Held) step.Report(Verdict.Almost, "Keep Jump held after the repress.");
                else if (peak.Uncertain) step.Report(Verdict.Observed, "Jump input reset");
                else if (!peak.Gained) step.Report(Verdict.Observed, "No extra height");
                else step.Complete("Jump repressed and held");
            });
    }
}
