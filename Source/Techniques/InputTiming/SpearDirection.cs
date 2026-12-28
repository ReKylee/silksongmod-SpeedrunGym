using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Combat;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.InputTiming;

internal static class SpearDirection {
    private const string ReleaseDirections = "Release Up and Down before spearing.";

    private static readonly Pattern<Game.SpearWindup> Windup =
        (SpearWindup | ToolSelected)
            .Where(input => input is Game.SpearWindup, otherwise: _ =>
                new Correction("Quick Cast selected a tool slot.", ReleaseDirections))
            .Select(input => (Game.SpearWindup)input) with {
                Prompts = [Control.Up.Release, Control.Down.Release with { Together = true }, .. SpearWindup.Prompts]
            };

    internal static readonly Pattern<Silkspear.After<Game.Slash>> AfterPogo =
        CheckDirection(Pogo, replacedBy: SprintAttack);

    internal static readonly Pattern<Silkspear.After<Game.SprintAttack>> AfterSprintAttack =
        CheckDirection(SprintAttack, replacedBy: Slash);

    private static Pattern<Silkspear.After<T>> CheckDirection<T>(Pattern<T> opener, IPattern<Game.GameAction> replacedBy)
        where T : Game.GameAction =>
        Silkspear.AfterAttack(opener, replacedBy, Windup) with {
            Feedback = move => move.Spear.Windup.VerticalHeld
                ? [new Correction("Up or Down held at cast start.", ReleaseDirections)]
                : []
        };

    internal static readonly Technique Definition = new(
        "spear-direction", "Silkspear direction", Category.InputTiming, "Skill inputs", "Silk Spear",
        [new(AfterPogo, "After pogo"), new(AfterSprintAttack, "After dash attack")],
        "Holding Up or Down can select a tool and delay Silkspear, even with an empty tool slot.",
        "Cast Silkspear without holding Up or Down.");
}
