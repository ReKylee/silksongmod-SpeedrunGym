using SpeedrunGym.Attempts;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Practice.Sequences;

internal static class JumpSequences {
    internal static readonly Metric Repress = new("Jump repress");
    internal static readonly Metric HeightGain = new("Gain vs regular jump", MetricFormat.Gain, zeroLabel: "Normal");
    internal static readonly Metric ClingTime = new("Cling");
    private static readonly Metric Rise = new("Rise", MetricFormat.Units, HeightReference.FullHeight);

    internal static Measure? WallRise(float? height) => height is > 0 ? new Measure(Rise, height.Value) : null;

    internal const string RepressCue = "Repress Jump sooner.";
    internal static readonly Resource StepGuide = MovementGuide("stepjumps--lazyman-jumps");
    internal static readonly Resource StepComparison = MovementClip("Height comparison", "stepjump-comparison.mp4");

    internal static Step<Tick> DashIntoDip(this PracticeSession session) =>
        session.Sequence().Start(session.Sprints.DipDash, Press(session.Inputs.Dash))
            .Until(session.Sprints.DipCancelled)
            .Then(session.Sprints.DipDashReleased, Release(session.Inputs.Dash));
}
