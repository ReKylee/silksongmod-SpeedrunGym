using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.CircletSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothTurnaround {
    internal static void Define(CircletSequences circlet) {
        var session = circlet.Session;
        var input = session.Inputs;
        var strikes = session.Circlet;
        if (!session.Version.CircletTurnaround) return;
        var turn = session.Combat("sawtooth-turnaround", "Circlet turnaround")
            .Group(GroupName, Icon)
            .Name("Sawtooth turn-arounds")
            .Describe("Hit with both circlet sides and the needle.")
            .Target("Both circlet sides and the needle damage one target.")
            .Resources(
                CombatGuide("sawtooth-turn-arounds"),
                CombatClip("Choir Clapper", "sawtooth-turn-arounds.gif"))
            .Sequence();

        var turned = turn.From(circlet.OpenCloak, (circlet.Jump, [Note("face away"), .. circlet.Jump.Prompts]))
            .Then(strikes.StrikeTurn, Press(input.Move, "turn"), With(input.Attack)).If(hit => !hit.DoubleJump);
        turn.On(strikes.StrikeEnded, hit => {
            if (hit.DoubleJump) return;
            if (!turn.Has(turned)) {
                turn.Cancel();
                return;
            }
            if (hit.Damage == 0) {
                circlet.Miss(turn, hit, SkillMatch.Turn);
                return;
            }
            const Strike both = Strike.Left | Strike.Right;
            bool full = hit.SameTarget(both | Strike.Needle);
            circlet.Score(turn, hit, SkillMatch.Turn, full ? Verdict.Good : Verdict.Almost,
                full ? "Both sides and needle connected" : hit.SameTarget(both)
                    ? "Add the needle follow-up." : "Turn while the slash is active.");
        });
    }
}
