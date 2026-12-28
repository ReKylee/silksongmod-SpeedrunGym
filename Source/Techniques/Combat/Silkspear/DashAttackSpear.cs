using SpeedrunGym.Sequences;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class DashAttackSpear {
    private static Pattern<Silkspear.After<Game.SprintAttack>> Cast(bool rising) =>
        Silkspear.AfterSprintAttack(Silkspear.Aim(rising));

    internal static readonly Technique Definition = new(
        "dash-attack-spear", "Dash attack spear", Category.Combat, "Silkspear", "Silk Spear",
        [new(Cast(rising: false), "Low"), new(Cast(rising: true), "Rising")],
        "Let go of Left and Right before casting to stay low. Keep Up and Down clear for Silkspear.",
        "Cast on the first available frame after the dash attack.") {
        Name = "Dash attack Spear",
        Aliases = "Dash slash into spear",
        DefaultMarginMs = 60f,
        Resources = [
            CombatGuide("dash-attack-spear"),
            CombatClip("Lace 1", "dash-attack-spear.gif"),
            Video(28, 5, "Low cast"),
        ]
    };
}
