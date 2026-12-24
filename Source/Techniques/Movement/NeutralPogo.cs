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
            .Group("Pogos", TechniqueIcon.Needle)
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
        var sequence = pogo.Sequence(requires: Ability.Downspike);
        sequence.When(input.Jump.Performed, Press(input.Jump)).If(_ => !sequence.Running);
        sequence.On(session.Landed, _ => {
            if (!sequence.Running) sequence.Cancel();
        });
        sequence.Start(dive.ThrustStarted, Press(input.Down), With(input.Attack))
            .Until(dive.ThrustCancelled)
            .When(dive.Centered, Release(input.Move))
            .When(dive.ThrustBuffered, Press(input.Jump, "buffer"))
            .Then(dive.ThrustLanded, Note("land"))
            .Then(dive.ThrustFollowUp, Press(input.Move))
            .Collect(follow => follow.Alignment is { } ms ? new Measurement(alignment, ms) : null)
            .Time(direction, follow => follow.Direction, "Move sooner after landing.")
            .Time(new Metric("Jump"), follow => follow.Jump, buffer)
            .Do(follow => {
                if (follow.Moved && follow.Launched) {
                    bool measured = follow.Alignment.HasValue && follow.Direction.HasValue && follow.Jump.HasValue;
                    sequence.Complete(measured ? "Pogo aligned" : "Pogo landing and follow-up confirmed");
                }
                else sequence.Report(Verdict.Almost, follow.Moved ? buffer : "Move again after landing.");
            });
        sequence.On(dive.LostNeutral, early => sequence.Report(Verdict.Missed,
            early.HasValue ? "Wait for the landing before moving." : "Release movement before landing.",
            new(Measurement.Time(direction, early))));
    }
}
