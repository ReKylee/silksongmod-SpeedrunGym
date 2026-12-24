using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Sequences.CircletPractice;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothFloat {
    internal static void Define(CircletPractice circlet) {
        var floating = circlet.Session.Combat("sawtooth-float", "Float circlet")
            .Group(GroupName, Icon)
            .Describe("Open the cloak with Circlet equipped. An available double jump may trigger first.")
            .Target("Hit the target with the cloak slash.")
            .Route();

        floating.From(circlet.OpenCloak);
        circlet.DirectHit(floating, doubleJump: false);
    }
}
