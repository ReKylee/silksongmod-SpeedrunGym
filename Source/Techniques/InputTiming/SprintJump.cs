using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.JumpSequences;

namespace SpeedrunGym.Techniques.InputTiming;

internal static class SprintJump {
    internal static void Define(PracticeSession session) {
        var peakHeight = new Metric("Peak", MetricFormat.Units);
        var input = session.Inputs;
        var sprint = session.Sprints;
        var height = session.InputTiming("sprint-height", "Sprint jump height")
            .Group("Jump inputs", TechniqueIcon.SwiftStep)
            .Describe("Hold Jump until Hornet stops gaining height.")
            .Target("Match the height of a full sprint jump.")
            .Sequence();

        height.Start(sprint.SprintLaunch, Hold(input.Dash))
            .Until(sprint.SprintCancelled)
            .When(sprint.SprintLaunch, Hold(input.Jump)).If(launch => launch.Held)
            .Then(sprint.SprintPeak, Note("reach full height"))
            .Do(peak => {
                var (grade, cue) = peak.Gained ? (Verdict.Observed, "Above full height")
                    : !peak.Low ? (Verdict.Good, "Full height")
                    : !peak.HeldThroughout ? (Verdict.Almost, "Hold Jump longer.")
                    : (Verdict.Observed, "Below full height");
                height.Report(grade, cue, new(new Measurement(HeightGain, peak.Extra), new Measurement(peakHeight, peak.Height)));
            });
    }
}
