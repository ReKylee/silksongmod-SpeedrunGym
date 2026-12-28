using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Combat;

internal static class TurnaroundSpear {
    internal static readonly Pattern<Silkspear.Match> Sequence =
        Silkspear.From(SpearWindup.Where(windup => windup.Turning) with {
            Prompts = [new(null, "face away"), Control.Move.Turn, SpearWindup.Prompts.Single() with { Together = true }]
        }) with {
            Feedback = cast => [new Duration("Spear windup to release", cast.Windup, cast.Release)]
        };

    internal static readonly Technique Definition = new(
        "turnaround-spear", "Turnaround spear", Category.Combat, "Silkspear", "Silk Spear",
        [new(Sequence)],
        "Face away from the enemy, then turn toward it and cast Silkspear.",
        "Press the direction and cast together.") {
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
