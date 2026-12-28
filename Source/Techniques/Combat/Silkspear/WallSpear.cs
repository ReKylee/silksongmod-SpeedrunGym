using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class WallSpear {
    private static readonly TimeSpan ReturnWindow = TimeSpan.FromMilliseconds(800);

    // Enemy damage and the wall cancel can arrive in either callback order.
    internal static readonly Pattern<(Game.Cast Release, Game.SpearContact First, Game.SpearContact? Second)> Sequence = (
        from windup in SpearWindup with { Prompts = [new(null, "enemy before wall"), .. SpearWindup.Prompts] }
        // An interrupted throw alone says nothing about the player's aim.
        from release in Silkspear.Fire with { Missing = null }
        from first in SpearContact with { ExpiresOn = SpearEnd }
        // A wall-only throw stays live until the projectile returns.
        from finish in (SpearContact | SpearEnd) with { FinishWithin = ReturnWindow }
        where finish is Game.SpearContact || first.Target == Game.SpearTarget.Wall
        select (Release: release, First: first, Second: finish as Game.SpearContact)
    ) with {
        Feedback = move => {
            var wall = move.Second is { Target: Game.SpearTarget.Wall } second ? second : move.First;
            var travel = new Duration("Spear release to wall", move.Release, wall);
            return move.Second is null
                ? [travel, new Correction("Wall cancel without enemy damage.", "Line up a target before the wall.")]
                : [travel];
        }
    };

    internal static readonly Technique Definition = new(
        "wall-spear", "Wall-cancel spear", Category.Combat, "Silkspear", "Silk Spear",
        [new(Sequence)],
        "Aim through the enemy into a nearby wall to bring the spear back sooner.",
        "Damage the target and shorten the spear's return against the wall.") {
        Name = "Wall cancel Spears",
        Aliases = "Wounces Wall bounce spears",
        Resources = [
            CombatGuide("wall-cancel-spears"),
            CombatClip("Grand Mother Silk", "wall-cancel-spear.gif"),
            Video(22, 44),
        ]
    };
}
