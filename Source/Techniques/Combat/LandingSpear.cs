using SpeedrunGym.Attempts;
using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique LandingSpear = new(
        "landing-spear", "Landing spear", Category.Combat, "Silkspear", "Silk Spear",
        Watch.None, order: 70,
        variations: [Line(Jump, Together(Mark.Finish, Cue("land"), Press(Control.QuickCast)))],
        description: "Cast on landing to shorten the spear and needle animations.",
        target: "Start the cast on landing.",
        name: "Landing Spears",
        resources: [
            CombatGuide("landing-spears"),
            CombatClip("Bell Beast", "landing-spear.gif"),
            Video(23, 29),
        ],
        compose: static (play, move) => {
            var spear = play.Spears;
            const int windowMs = 250;
            spear.WatchCast(move, SpearWatch.Landing, windowMs);
            spear.Jumped += () => move.Confirm(Mark.Jump);
            spear.LandingExpired += move.Cancel;
            spear.Resolved += () => {
                if (spear.Offset is { } offset && Interval.WithinMargin(offset.Milliseconds, windowMs))
                    spear.Match(move, MatchKind.Timing, "Cast near landing", new(Measure.Time(Metric.LandingOffset, offset)));
            };
        });
}
