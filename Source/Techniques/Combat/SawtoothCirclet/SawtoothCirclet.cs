using System.Collections.Generic;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothCirclet {
    // Opening the cloak during ordinary movement isn't evidence of an attempted hit.
    internal static Pattern<Game.CircletEnd> Contact(Pattern<Game.CircletEnd> activation) =>
        activation.Where(slash => slash.Connected || slash.WasBlocked(Game.Strike.Circlet)) with {
            Feedback = slash => Report(slash)
        };

    internal static IReadOnlyList<Feedback> Report(Game.CircletEnd slash, Feedback? followUp = null, Duration? timing = null) {
        List<Feedback> report = [];
        if (slash.Damage is { } amount) report.Add(new Damage("Circlet damage", amount));
        if (timing != null) report.Add(timing);
        if (!slash.Connected && followUp is not Blocked) {
            if (slash.WasBlocked(Game.Strike.Circlet))
                followUp = new Blocked("Circlet made contact without dealing damage.");
            else
                report.Add(new Correction("Circlet dealt no damage.", "Open the cloak closer to the target."));
        }
        if (followUp != null) report.Add(followUp);
        return report;
    }
}
