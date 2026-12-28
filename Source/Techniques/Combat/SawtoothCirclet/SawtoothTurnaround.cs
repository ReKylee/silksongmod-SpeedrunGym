using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Strike = SpeedrunGym.Game.Strike;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothTurnaround {
    private const Strike BothSides = Strike.Left | Strike.Right;

    internal static readonly Pattern<Game.CircletEnd> Sequence = CircletEnd.Where(slash =>
        slash.Turned && (NeedleSwing(slash) != null || slash.WasBlocked(Strike.Needle)
            || slash.HitSameTarget(Strike.Needle) || HitBothSides(slash))) with {
        Prompts = [new(null, "face away"), .. Jump.Prompts, .. Float.Prompts, .. TurnSlash.Prompts],
        Feedback = slash => SawtoothCirclet.Report(slash, Contact(slash),
            NeedleSwing(slash) is { } swing ? new Duration("Circlet to needle swing", slash.Start, swing) : null)
    };

    private static Game.Slash? NeedleSwing(Game.CircletEnd slash) =>
        slash.Swing is { Direction.IsHorizontal: true } swing ? swing : null;

    private static bool HitBothSides(Game.CircletEnd slash) =>
        slash.HitSameTarget(Strike.Left) && slash.HitSameTarget(Strike.Right);

    private static Feedback? Contact(Game.CircletEnd slash) {
        if (slash.HitSameTarget(BothSides | Strike.Needle)) return null;
        if (slash.SupportsTurnaround == false)
            return new Blocked("Extra turnaround hit patched on this version.");

        bool needleHit = slash.HitSameTarget(Strike.Needle);
        if (!needleHit && slash.WasBlocked(Strike.Needle))
            return new Blocked("The needle made contact without dealing damage.");

        if (slash.HitSameTarget(BothSides)) {
            if (needleHit)
                return new Correction("The needle hit a different target.", "Aim all three hits at the same target.");
            return NeedleSwing(slash) != null
                ? new Correction("The needle dealt no damage.", "Bring the needle swing into range.")
                : new Correction("Both sides hit without the needle.", "Add the needle follow-up.");
        }

        if (HitBothSides(slash))
            return new Correction("The two sides hit different targets.", "Aim both hits at the same target.");

        if (slash.SupportsTurnaround == null)
            return new Blocked("Turnaround hit unverified on this version.");
        if (!slash.Connected) return null;

        var missingSide = slash.HitSameTarget(Strike.Left) ? Strike.Right : Strike.Left;
        return slash.WasBlocked(missingSide)
            ? new Blocked("One Circlet side made contact without dealing damage.")
            : new Correction("No target took damage from both sides.", "Face away first, then turn during the slash.");
    }

    internal static readonly Technique Definition = new(
        "sawtooth-turnaround", "Circlet turnaround", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        [new(Sequence)],
        "Hit with both circlet sides and the needle.",
        "Both circlet sides and the needle damage one target.") {
        Name = "Sawtooth turn-arounds",
        AvailabilityWarning = static () => Game.Availability.CircletTurnaround switch {
            false => "The extra hit is unavailable on this version.",
            null => "Extra hit support is unknown on this version.",
            true => null
        },
        Resources = [
            CombatGuide("sawtooth-turn-arounds"),
            CombatClip("Choir Clapper", "sawtooth-turn-arounds.gif"),
        ]
    };
}
