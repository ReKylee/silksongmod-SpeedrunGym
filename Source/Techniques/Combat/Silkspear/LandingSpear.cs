using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class LandingSpear {
    internal readonly record struct Match(Game.Landing Landing, Game.SpearWindup Windup, Game.Cast Release);

    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(250);

    internal static readonly Pattern<Match> AfterLanding = (
        from landing in Landing with { Prompts = [.. Jump.Prompts, .. Landing.Prompts] }
        from windup in SpearWindup with { ExpiresOn = Jump, FinishWithin = Window }
        where windup.Grounded
        from release in Silkspear.Fire
        select new Match(landing, windup, release)
    ) with { Feedback = Describe };

    internal static readonly Pattern<Match> BeforeLanding = (
        from windup in SpearWindup.Where(cast => !cast.Grounded) with {
            Prompts = [.. Jump.Prompts, .. SpearWindup.Prompts]
        }
        from landing in Landing with { ExpiresOn = Silkspear.Release | SpearEnd, FinishWithin = Window }
        from release in Silkspear.Fire
        select new Match(landing, windup, release)
    ) with { Feedback = Describe };

    private static Feedback[] Describe(Match spear) {
        var offset = spear.Windup.ElapsedSince(spear.Landing);
        bool early = offset < TimeSpan.Zero;
        return [
            new Duration("Cast vs landing", offset, early ? "Cast closer to the ground." : "Cast sooner as you land.") {
                Landing = true,
                Frames = spear.Windup.Frame - spear.Landing.Frame,
                Problem = early ? "Cast too early." : "Cast too late."
            }
        ];
    }

    internal static readonly Technique Definition = new(
        "landing-spear", "Landing spear", Category.Combat, "Silkspear", "Silk Spear",
        [new(AfterLanding, "After landing"), new(BeforeLanding, "Before landing")],
        "Cast on landing to shorten the spear and needle animations.",
        "Start the cast on landing.") {
        Name = "Landing Spears",
        DefaultLandingMarginMs = Pattern.DefaultMarginMs,
        Resources = [
            CombatGuide("landing-spears"),
            CombatClip("Bell Beast", "landing-spear.gif"),
            Video(23, 29),
        ]
    };
}
