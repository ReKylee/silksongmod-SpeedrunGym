using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique PogoSpear = new(
        "pogo-spear", "Pogo spear", Category.Combat, "Silkspear", "Silk Spear",
        Watch.QuickCast, order: 110,
        variations: [Variant("low", "Low", Pogo, Together(Mark.Direction, Release(Control.Down), Release(Control.Move)), Cast),
            Variant("rising", "Rising", Pogo, Together(Mark.Direction, Release(Control.Down), Hold(Control.Move)), Cast)],
        description: "Release directions before casting to stay low. You can still spear if the pogo misses or gets blocked.",
        target: "Cast on the first available frame after the pogo.",
        timing: new(60, [Metric.CastDelay]), name: "Pogo Spears",
        aliases: "Neutral pogo spear",
        resources: [
            CombatGuide("pogo-spears"),
            CombatClip("Last Judge", "pogo-spear.gif"),
            Video(23, 53, "Cast height"),
        ],
        compose: static (play, move) => {
            play.Spears.Pogo.Follow(move, Metric.CastDelay,
                () => move.Confirm(Mark.DownAttack), static cast => cast.Clear);
        });
}
