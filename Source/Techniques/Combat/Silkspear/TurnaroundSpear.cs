using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class TurnaroundSpear {
    internal static readonly Pattern<Silkspear.Match> Sequence =
        Silkspear.From(SpearWindup.Where(windup => windup.Turning) with {
            Prompts = [new(null, "face away"), Control.Move.Turn, .. SpearWindup.Prompts]
        }) with {
            Feedback = cast => [new Duration("Spear windup to release", cast.Windup, cast.Release)]
        };

    internal static readonly Technique Definition = new(
        "turnaround-spear", "Turnaround spear", Category.Combat, "Silkspear", "Silk Spear",
        [new(Sequence)],
        "Cast as Hornet turns toward the enemy to cut off part of the spear animation.",
        "Start the cast during the turn.") {
        Name = "Turn-around Spears",
        Aliases = "Turnaround spear",
        Resources = [
            CombatGuide("turn-around-spears"),
            CombatClip("Moorwing", "turn-around-spear.gif"),
            CombatClip("Slower turnaround", "turn-around-spear-2.gif"),
            Video(25, 7),
        ]
    };
}
