using SpeedrunGym.Game;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class PogoSpear {
    private static Pattern<Silkspear.After<Game.Slash>> Cast(bool rising) =>
        Silkspear.AfterPogo(Silkspear.Aim(rising, release: Control.Down));

    internal static readonly Technique Definition = new(
        "pogo-spear", "Pogo spear", Category.Combat, "Silkspear", "Silk Spear",
        [new(Cast(rising: false), "Low"), new(Cast(rising: true), "Rising")],
        "Release directions before casting to stay low. You can still spear if the pogo misses or gets blocked.",
        "Cast on the first available frame after the pogo.") {
        Name = "Pogo Spears",
        Aliases = "Neutral pogo spear",
        DefaultMarginMs = 60f,
        Resources = [
            CombatGuide("pogo-spears"),
            CombatClip("Last Judge", "pogo-spear.gif"),
            Video(23, 53, "Cast height"),
        ]
    };
}
