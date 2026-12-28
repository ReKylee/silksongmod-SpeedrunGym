using SpeedrunGym.Sequences;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothDoubleJump {
    internal static readonly Pattern<Game.CircletEnd> Sequence =
        SawtoothCirclet.Contact(CircletEnd.Where(slash => slash.Start.DoubleJump)) with {
            Prompts = DoubleJump.Prompts
        };

    internal static readonly Technique Definition = new(
        "sawtooth-double-jump", "Double jump circlet", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        [new(Sequence)],
        "Trigger Circlet with a double jump near the target.",
        "Deal damage with the double jump.");
}
