using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.SpearSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class LandingSpear {
    internal static void Define(SpearSequences spear) {
        var offset = new Metric("Cast vs landing", MetricFormat.Offset);
        var session = spear.Session;
        var input = session.Inputs;
        var casts = session.Spear;
        const int landingMs = 250;
        var landing = session.Combat("landing-spear", "Landing spear")
            .Group(GroupName, Icon)
            .Name("Landing Spears")
            .Describe("Cast on landing to shorten the spear and needle animations.")
            .Target("Start the cast on landing.")
            .Resources(
                CombatGuide("landing-spears"),
                CombatClip("Bell Beast", "landing-spear.gif"),
                Video(23, 29))
            .Sequence(requires: Ability.Silkspear, timeoutMs: landingMs);

        landing.When(input.Jump.Performed, Press(input.Jump));
        landing.Start(session.Landed, Note("land"))
            .When(casts.Released, With(input.QuickCast)).If(NearLanding);
        landing.On(casts.CastEnded, cast => {
            if (!NearLanding(cast)) return;
            landing.Measure(Measurement.Time(offset, cast.LandingOffset));
            spear.Resolve(landing, cast, SkillMatch.Timing, "Cast near landing");
        });

        static bool NearLanding(SpearCast cast) =>
            cast.LandingOffset is { } gap && Interval.WithinMargin(gap.Milliseconds, landingMs);
    }
}
