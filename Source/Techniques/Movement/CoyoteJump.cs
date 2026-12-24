using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class CoyoteJump {
    internal static void Define(PracticeSession session) {
        var windowTime = new Metric("Time off ledge", MetricFormat.Duration);
        var late = new Metric("Past ledge window");
        var input = session.Inputs;
        var ledge = session.Edges;
        var coyote = session.Movement("coyote-jump", "Coyote jump")
            .Group("Jumps", "Hornet_Double_Jump_Prompt")
            .Name("Coyote Jumps")
            .Describe("Buffer Jump near the edge to take off farther across the gap.")
            .Target("Leave the ledge before the ground jump starts.")
            .Resources(
                MovementGuide("coyote-jumps"),
                MovementClip("Ledge jump", "coyote-jump.gif"),
                MovementClip("Takeoff", "coyote-jump-slow.gif", "Slow motion"))
            .Sequence();

        coyote.When(ledge.EdgeDash, Press(input.Dash))
            .Until(ledge.EdgeLost)
            .When(ledge.EdgeBuffered, Press(input.Jump, "buffer"))
            .When(ledge.EdgeJump, Note("leave the ledge"))
            .Do(window => coyote.Report(Verdict.Good, "Coyote jump confirmed", new(Measurement.Time(windowTime, window))));
        coyote.On(ledge.EdgeMiss, miss => coyote.Report(Verdict.Missed,
            miss.Buffered ? "Start the dash farther from the edge." : "Press Jump sooner.",
            new(Measurement.Time(late, miss.Late))));
    }
}
