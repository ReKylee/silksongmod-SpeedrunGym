namespace SpeedrunGym.Practice.Sequences;

internal enum SkillMatch {
	Basic,
	Input,
	Timing,
	Turn,
	Combination,
	Contact
}

// A single cast or strike can advance several pinned steps. Score the most specific tracked match once.
internal sealed class SkillResult {
	private string? compact;
	private Measurements measurements;
	private string message = "";
	private Verdict? outcome;
	private SkillMatch priority;
	private Sequence? winner;

	internal void Offer(Sequence sequence, SkillMatch rank, Verdict? verdict, string text, string? shortText = null) {
		if (sequence.Tracked && (winner == null || rank > priority)) {
			winner = sequence;
			priority = rank;
			outcome = verdict;
			message = text;
			compact = shortText;
			measurements = sequence.Samples;
		}

		sequence.Resolve(verdict);
	}

	internal void Publish() {
		if (winner == null) return;
		if (outcome is { } verdict) winner.Publish(verdict, message, measurements, compact);
		else winner.Record(message, measurements);
		winner = null;
	}
}
