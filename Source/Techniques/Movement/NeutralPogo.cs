using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class NeutralPogo {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var alignment = new Metric("Pogo landing", MetricFormat.Offset);
        var direction = new Metric("Move again");
        const string buffer = "Buffer Jump just before landing.";
        var pogo = session.Movement("neutral-pogo", "Neutral pogo")
            .Group("Pogos", "prompt_nail_art")
            .Name("Neutral Pogos")
            .Describe(buffer + " Release Left and Right until you touch down to skip the stun. You can keep holding Down.")
            .Target("End the pogo on landing and jump again immediately.")
            .Aliases("Pogo NILs Pogo lag canceling")
            .Landing(alignment, 40, "Start the pogo higher.", "Start the pogo lower.")
            .Resources(
                MovementGuide("neutral-pogos--pogo-nils--pogo-lag-canceling"),
                MovementClip("Neutral landing", "npogo.gif"),
                MovementClip("Pogo height", "ox-pogo-examples.mp4", "Ox"),
                Video(19, 21, "Jump buffer"));

        var dive = session.Thrusts;
        var route = pogo.Route(requires: Ability.Downspike);
        route.When(input.Jump.Performed).If(_ => !route.Running);
        route.On(session.Landed, _ => {
            if (!route.Running) route.Cancel();
        });
        route.Start(dive.ThrustStarted, input.Pogo.Prompts)
            .Until(dive.ThrustCancelled)
            .When(dive.Centered, Release(input.Move))
            .When(dive.ThrustBuffered, Press(input.Jump, "buffer"))
            .Then(dive.ThrustLanded, Note("land"))
            .Then(dive.ThrustFollowUp, Press(input.Move))
            .Collect(follow => follow.Alignment is { } ms ? new Measure(alignment, ms) : null)
            .Time(direction, follow => follow.Direction, "Move sooner after landing.")
            .Time(new Metric("Jump"), follow => follow.Jump, buffer)
            .Do(follow => {
                if (follow.Moved && follow.Launched) route.Complete("Pogo landing and follow-up confirmed");
                else route.Report(Verdict.Almost, follow.Moved ? buffer : "Move again after landing.");
            });
        route.On(dive.LostNeutral, early => route.Report(Verdict.Missed,
            early.HasValue ? "Wait for the landing before moving." : "Release movement before landing.",
            new(Measure.Time(direction, early))));
    }
}
