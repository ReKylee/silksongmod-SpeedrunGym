using SpeedrunGym.Practice;

namespace SpeedrunGym.Practice.Sequences;

internal enum SkillMatch { Basic, Input, Timing, Turn, Combination, Contact }

// A single cast or strike can advance several pinned steps. Score the most specific tracked match once.
internal sealed class SkillResult {
    private Sequence? winner;
    private SkillMatch priority;
    private Verdict? outcome;
    private string message = "";
    private string? compact;
    private Measurements measurements;

    internal void Offer(Sequence route, SkillMatch rank, Verdict? verdict, string text, string? shortText = null) {
        if (route.Tracked && (winner == null || rank > priority)) {
            winner = route;
            priority = rank;
            outcome = verdict;
            message = text;
            compact = shortText;
            measurements = route.Samples;
        }
        route.Resolve(verdict);
    }

    internal void Publish() {
        if (winner == null) return;
        if (outcome is { } verdict) winner.Publish(verdict, message, measurements, compact);
        else winner.Record(message, measurements);
        winner = null;
    }
}
