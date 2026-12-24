using System;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal sealed class PracticeSession {
    private readonly AttemptHistory?[] histories = new AttemptHistory[Catalog.All.Count];
    private readonly string?[] hints = new string[Catalog.All.Count];

    internal PracticeSession(GameCapabilities capabilities) {
        Capabilities = capabilities;
        Options = new(Progress);
    }

    internal PracticeOptions Options { get; }
    internal GameCapabilities Capabilities { get; }
    internal PinnedInputs Progress { get; } = new();
    internal AttemptHistory this[Technique key] => histories[(int)key] ??= new AttemptHistory();
    internal event Action<Result>? ResultReady;
    internal event Action<string, string>? NoticeReady;

    internal string? LastHint(Technique key) => hints[(int)key];

    internal void Hint(Technique key, string? hint) {
        if (hint == null || Options.Tracks(key)) hints[(int)key] = hint;
    }

    internal void ClearHistory(Technique key) {
        histories[(int)key]?.Clear();
        hints[(int)key] = null;
    }

    internal void Notice(string title, string message) => NoticeReady?.Invoke(title, message);

    internal void Report(Technique key, string success, Measurements measurements, string? compact = null, bool merged = false) {
        if (!Options.Tracks(key)) return;
        var timing = Options.TimingFor(key).Evaluate(measurements);
        var verdict = timing == null ? Verdict.Observed : Verdict.Good;
        if (timing?.Outside is { } error) {
            verdict = Verdict.Almost;
            success = Metrics.Correction(key, error);
            compact = error.Metric == Metric.HeightAlignment ? success : Metrics.Label(error.Metric) + " late";
        }
        Record(new Result(key, verdict, success, measurements, compact, timed: true), merged);
    }

    internal void Report(Technique key, Verdict verdict, string message, Measurements measurements = default,
        string? compact = null) {
        if (Options.Tracks(key)) Record(new Result(key, verdict, message, measurements, compact));
    }

    private void Record(in Result result, bool merged = false) {
        hints[(int)result.Technique] = null;
        this[result.Technique].Append(result);
        if (!merged) ResultReady?.Invoke(result);
    }
}
