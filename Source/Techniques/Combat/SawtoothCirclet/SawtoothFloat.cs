using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothFloat {
    internal static readonly Pattern<Game.CircletEnd> Activation = CircletEnd.Where(slash => !slash.Start.DoubleJump);
    internal static readonly Pattern<Game.CircletEnd> Sequence = SawtoothCirclet.Contact(Activation) with {
        Prompts = [Control.Jump.Hold.WithContext("to open cloak")]
    };

    internal static readonly Technique Definition = new(
        "sawtooth-float", "Float circlet", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        [new(Sequence)],
        "Open the cloak with Circlet equipped. An available double jump may trigger first.",
        "Hit the target with the cloak slash.");
}
