using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique TurnaroundSpear = new(
        "turnaround-spear", "Turnaround spear", Category.Combat, "Silkspear", "Silk Spear",
        Watch.None, order: 80,
        variations: [Line(At(Mark.Ready, Cue("face away")), At(Mark.Turn, Turn), Cast)],
        description: "Cast as Hornet turns toward the enemy to cut off part of the spear animation.",
        target: "Start the cast during the turn.",
        name: "Turn-around Spears",
        aliases: "Turnaround spear",
        resources: [
            CombatGuide("turn-around-spears"),
            CombatClip("Moorwing", "turn-around-spear.gif"),
            CombatClip("Slower turnaround", "turn-around-spear-2.gif"),
            Video(25, 7),
        ],
        compose: static (play, move) => {
            var spear = play.Spears;
            spear.WatchCast(move);
            spear.Started += () => {
                if (!spear.Turning) return;
                move.Confirm(Mark.Turn);
                move.Confirm(Mark.Cast);
            };
            spear.Resolved += () => {
                if (spear.Turning) spear.Match(move, MatchKind.Turn, "Cast during the turn");
            };
        });
}
