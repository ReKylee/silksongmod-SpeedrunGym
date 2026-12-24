using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique DashAttackSpear = new(
        "dash-attack-spear", "Dash attack spear", Category.Combat, "Silkspear", "Silk Spear",
        Watch.QuickCast, order: 100,
        variations: [Variant("low", "Low", [.. SprintAttack, At(Mark.Direction, Release(Control.Move)), Cast]),
            Variant("rising", "Rising", [.. SprintAttack, At(Mark.Direction, Hold(Control.Move)), Cast])],
        description: "Let go of Left and Right before casting to stay low. Keep Up and Down clear for Silkspear.",
        target: "Cast on the first available frame after the dash attack.",
        timing: new(60, [Metric.CastDelay]), name: "Dash attack Spear",
        aliases: "Dash slash into spear",
        resources: [
            CombatGuide("dash-attack-spear"),
            CombatClip("Lace 1", "dash-attack-spear.gif"),
            Video(28, 5, "Low cast"),
        ],
        compose: static (play, move) => {
            play.Spears.Sprinting += sprinting => {
                if (sprinting) move.Confirm(Mark.Sprint);
                else move.Cancel();
            };
            play.Spears.Sprint.Follow(move, Metric.CastDelay, () => {
                move.Confirm(Mark.Sprint);
                move.Confirm(Mark.SprintAttack);
            }, static cast => cast.Clear);
        });
}
