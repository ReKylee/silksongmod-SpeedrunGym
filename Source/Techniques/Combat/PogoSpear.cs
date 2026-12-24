using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.SpearSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class PogoSpear {
    internal static void Define(SpearSequences spear) {
        var pogo = spear.Session.Combat("pogo-spear", "Pogo spear")
            .Group(GroupName, Icon)
            .Name("Pogo Spears")
            .Describe("Release directions before casting to stay low. You can still spear if the pogo misses or gets blocked.")
            .Target("Cast on the first available frame after the pogo.")
            .Aliases("Neutral pogo spear")
            .Resources(
                CombatGuide("pogo-spears"),
                CombatClip("Last Judge", "pogo-spear.gif"),
                Video(23, 53, "Cast height"));

        spear.FollowUp(pogo, CastOrigin.Pogo);
    }
}
