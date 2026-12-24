using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class PogoDashSlash {
    internal static void Define(PracticeSession session, Step<bool> pogoHit) {
        var input = session.Inputs;
        var slash = session.Combat("pogo-dash-slash", "Pogo dash slash")
            .Group("Needle", "prompt_nail_art")
            .Describe("Turn back after passing through the target, or slash forward to chase it.")
            .Target("Slash horizontally as soon as the dash allows.")
            .Resources(
                CombatGuide("pogo-dash-slash"),
                CombatClip("Turnaround slash", "pogo-dash-slash.gif"),
                Video(21, 52, "Practice spot"));
        var dash = session.Sequence(timeoutMs: 1200).From(pogoHit)
            .Then(input.ForwardDash);
        const string correction = "Slash sooner after the dash.";
        slash.Route("turnaround", "Turnaround", timeoutMs: 1200).From(dash)
            .SlashAfterDash(session, Metric.Slash, correction, turn: true).Finish("Turnaround slash");
        slash.Route("forward", "Forward", timeoutMs: 1200).From(dash)
            .SlashAfterDash(session, Metric.Slash, correction, turn: false).Finish("Forward slash");
    }
}
