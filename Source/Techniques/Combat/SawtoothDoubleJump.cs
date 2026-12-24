using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.CircletSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothDoubleJump {
    internal static void Define(CircletSequences circlet) {
        var session = circlet.Session;
        var input = session.Inputs;
        var jump = session.Combat("sawtooth-double-jump", "Double jump circlet")
            .Group(GroupName, Icon)
            .Describe("Trigger Circlet with a double jump near the target.")
            .Target("Deal damage with the double jump.")
            .Sequence(requires: Ability.Circlet | Ability.DoubleJump);

        var takeoff = jump.When(input.Jump.Performed, Press(input.Jump)).Until(session.Landed);
        jump.When(input.Jump.Released, Release(input.Jump)).If(_ => jump.Has(takeoff));
        jump.Start(session.Circlet.StrikeStarted, Press(input.Jump, "near target"))
            .If(hit => hit.DoubleJump).Until(session.Circlet.StrikeRejected);
        circlet.DirectHit(jump, doubleJump: true);
    }
}
