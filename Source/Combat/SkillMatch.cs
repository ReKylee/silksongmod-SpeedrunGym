using SpeedrunGym.Practice;

namespace SpeedrunGym.Combat;

// One cast or strike can advance multiple pins. Show the most specific tracked result.
internal enum MatchKind { Basic, Timing, Turn, Combination, Contact }

internal struct SkillMatch {
    private TechniqueState? winner;
    private MatchKind kind;
    private string? message;
    private Verdict verdict;
    private Measurements data;

    internal void Offer(TechniqueState move, MatchKind match, Verdict outcome, string text, Measurements values = default) {
        if (!move.Tracked || winner != null && kind >= match) return;
        winner = move;
        kind = match;
        message = text;
        data = values;
        verdict = outcome;
    }

    internal void Publish() {
        winner?.RecordOutcome(verdict, message!, data);
        this = default;
    }
}
