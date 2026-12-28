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
        from windup in SpearWindup.Before(Jump)
        where windup.Grounded && windup.Within(Window, after: landing)
        from release in Silkspear.Fire
        select new Match(landing, windup, release)
    ) with { Feedback = Describe };

    internal static readonly Pattern<Match> BeforeLanding = (
        from windup in SpearWindup.Where(cast => !cast.Grounded) with {
            Prompts = [.. Jump.Prompts, .. SpearWindup.Prompts]
        }
        from landing in Landing.Before(Silkspear.Release, SpearEnd)
        where landing.Within(Window, after: windup)
        from release in Silkspear.Fire
        select new Match(landing, windup, release)
    ) with { Feedback = Describe };

    private static Feedback[] Describe(Match spear) => [
        new Duration("Cast vs landing", spear.Landing, spear.Windup)
    ];

    internal static readonly Technique Definition = new(
        "landing-spear", "Landing spear", Category.Combat, "Silkspear", "Silk Spear",
        [new(AfterLanding, "After landing"), new(BeforeLanding, "Before landing")],
        "Cast on landing to shorten the spear and needle animations.",
        "Start the cast on landing.") {
        Name = "Landing Spears",
        Resources = [
            CombatGuide("landing-spears"),
            CombatClip("Bell Beast", "landing-spear.gif"),
            Video(23, 29),
        ]
    };
}
