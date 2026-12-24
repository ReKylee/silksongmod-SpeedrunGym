using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique WallSpear = new(
        "wall-spear", "Wall-cancel spear", Category.Combat, "Silkspear", "Silk Spear",
        Watch.None, order: 90,
        variations: [Line(At(Mark.Ready, Cue("enemy before wall")), Cast)],
        description: "Aim through the enemy into a nearby wall to bring the spear back sooner.",
        target: "Damage the target and shorten the spear's return against the wall.",
        name: "Wall cancel Spears",
        aliases: "Wounces Wall bounce spears",
        resources: [
            CombatGuide("wall-cancel-spears"),
            CombatClip("Grand Mother Silk", "wall-cancel-spear.gif"),
            Video(22, 44),
        ],
        compose: static (play, move) => {
            var spear = play.Spears;
            spear.WatchCast(move, SpearWatch.Wall);
            spear.Started += () => move.Confirm(Mark.Cast);
            spear.Contact += () => {
                if (spear.Hit && spear.AtWall) move.Confirm(Mark.Finish);
            };
            spear.Recovered += () => {
                if (!spear.AtWall) return;
                spear.WallResult(move, spear.Hit ? Verdict.Good : Verdict.Almost,
                    spear.Hit ? "Wall cancel confirmed" : "Line up a target before the wall.");
            };
        });
}
