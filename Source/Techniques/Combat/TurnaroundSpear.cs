using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.SpearSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class TurnaroundSpear {
    internal static void Define(SpearSequences spear) {
        var input = spear.Session.Inputs;
        var casts = spear.Session.Spear;
        var turn = spear.Session.Combat("turnaround-spear", "Turnaround spear")
            .Group(GroupName, Icon)
            .Name("Turn-around Spears")
            .Describe("Cast as Hornet turns toward the enemy to cut off part of the spear animation.")
            .Target("Start the cast during the turn.")
            .Aliases("Turnaround spear")
            .Resources(
                CombatGuide("turn-around-spears"),
                CombatClip("Moorwing", "turn-around-spear.gif"),
                CombatClip("Slower turnaround", "turn-around-spear-2.gif"),
                Video(25, 7))
            .Sequence(requires: Ability.Silkspear);

        turn.Note("face away");
        turn.Start(casts.CastStarted, Press(input.Move, "turn"), Press(input.QuickCast)).If(cast => cast.Turning);
        turn.On(casts.CastEnded, cast => {
            if (turn.Running) spear.Resolve(turn, cast, SkillMatch.Turn, "Cast during the turn");
        });
    }
}
