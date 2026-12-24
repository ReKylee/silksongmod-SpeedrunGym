using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.SpearSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class DashAttackSpear {
    internal static void Define(SpearSequences spear) {
        var dash = spear.Session.Combat("dash-attack-spear", "Dash attack spear")
            .Group(GroupName, Icon)
            .Name("Dash attack Spear")
            .Describe("Let go of Left and Right before casting to stay low. Keep Up and Down clear for Silkspear.")
            .Target("Cast on the first available frame after the dash attack.")
            .Aliases("Dash slash into spear")
            .Resources(
                CombatGuide("dash-attack-spear"),
                CombatClip("Lace 1", "dash-attack-spear.gif"),
                Video(28, 5, "Low cast"));

        spear.FollowUp(dash, CastOrigin.SprintAttack);
    }
}
