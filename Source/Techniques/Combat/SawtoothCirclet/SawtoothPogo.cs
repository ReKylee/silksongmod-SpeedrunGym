using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using Strike = SpeedrunGym.Game.Strike;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothPogo {
    internal static readonly Pattern<Game.CircletEnd> Sequence = CircletEnd.Where(slash =>
        slash.Swing?.Direction == Game.Direction.Down || slash.HitSameTarget(Strike.Pogo) || slash.WasBlocked(Strike.Pogo)) with {
        Prompts = [.. Jump.Prompts, .. Float.Prompts, .. Pogo.Prompts],
        Feedback = slash => SawtoothCirclet.Report(slash, Contact(slash),
            slash.Swing is { Direction: Game.Direction.Down } pogo ? new Duration("Circlet to pogo", slash.Start, pogo) : null)
    };

    private static Feedback? Contact(Game.CircletEnd slash) {
        if (!slash.HitSameTarget(Strike.Pogo))
            return slash.WasBlocked(Strike.Pogo)
                ? new Blocked("The pogo made contact without dealing damage.")
                : new Correction("Pogo dealt no damage.", "Bring the down attack into range.");

        return !slash.Connected || slash.HitSameTarget(Strike.Circlet | Strike.Pogo)
            ? null
            : new Correction("Circlet and pogo hit different targets.", "Aim both hits at the same target.");
    }

    internal static readonly Technique Definition = new(
        "sawtooth-pogo", "Circlet pogo cancel", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        [new(Sequence)],
        "Combine a circlet strike and a pogo on the same target.",
        "Damage one target with both hits.");
}
