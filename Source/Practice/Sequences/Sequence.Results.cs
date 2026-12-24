namespace SpeedrunGym.Practice.Sequences;

internal sealed partial class Sequence {
    internal void Complete(string message, string? compact = null, bool merged = false) {
        var data = Samples;
        Confirm();
        Record(message, data, compact, merged);
    }

    internal void Report(Verdict verdict, string message, Measurements? data = null, string? compact = null) {
        var values = data ?? Samples; // Read before Resolve clears the samples.
        Resolve(verdict);
        Publish(verdict, message, values, compact);
    }

    internal void Record(string message, Measurements data, string? compact = null, bool merged = false) {
        if (!Tracked || Technique == null) return;
        var targets = Technique.Timing;
        var score = targets.Evaluate(data);
        var verdict = score.HasValue || !targets.HasTargets ? Verdict.Good : Verdict.Observed;
        if (score?.Outside is { } error) {
            verdict = Verdict.Almost;
            (message, compact) = targets.Correction(error);
        }
        Publish(verdict, message, data, compact, merged);
    }

    // Delayed evidence, such as a walljump peak, must not clear the next attempt.
    internal void Publish(Verdict verdict, string message, Measurements data, string? compact = null, bool merged = false) {
        if (!Tracked || Technique == null) return;
        var result = new Result(Technique, verdict, message, data, compact);
        Technique.History.Append(result);
        if (!merged) session.Publish(result);
    }
}
