using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

internal sealed class TechniqueState {
    private readonly PracticeSession session;
    private readonly Technique technique;
    private AttemptHistory? history;
    private bool track;

    internal TechniqueState(PracticeSession session, Technique technique) {
        this.session = session;
        this.technique = technique;
        Timing = technique.Timing;
    }

    internal GameCapabilities Capabilities => session.Capabilities;
    internal Watch Watch => technique.Watch;
    internal bool Tracked => session.Enabled && track;
    internal bool Pinned => session.Enabled && session.Progress.Selected?.Technique == technique;
    internal bool Active => Tracked || Pinned;
    internal TimingRule Timing { get; private set; }
    internal AttemptHistory History => history ??= new();
    private string? hint;
    internal string? Hint {
        get => Tracked ? hint : null;
        set => hint = Tracked ? value : null;
    }

    internal void Configure(bool enabled, float? inputMs = null, float? landingMs = null) {
        track = enabled;
        Timing = technique.Timing.WithMargins(inputMs, landingMs);
        if (!Tracked) Hint = null;
    }

    internal void ClearHistory() {
        history?.Clear();
        Hint = null;
    }

    internal ActionChain Chain(double timeoutMs, int variant = 0) {
        var sequence = technique.Inputs[variant];
        if (sequence.Steps.Length == 0)
            throw new InvalidOperationException($"Add an On checkpoint to {sequence.Id} before starting a chain.");
        return new(this, timeoutMs, sequence.Steps);
    }

    internal void Confirm(Mark mark, int variant = -1) {
        if (Pinned) session.Progress.Confirm(mark, variant);
    }

    internal void Cancel() {
        if (Pinned) session.Progress.Cancel();
        Hint = null;
    }

    internal void Complete(string message, Measurements measurements = default, string? compact = null,
        int variant = -1, bool merged = false) {
        Confirm(Mark.Finish, variant);
        RecordOutcome(message, measurements, compact, merged);
    }

    internal void Report(Verdict verdict, string message, Measurements measurements = default,
        string? compact = null, int variant = -1) {
        if (verdict == Verdict.Good) Confirm(Mark.Finish, variant);
        else if (verdict is Verdict.Almost or Verdict.Missed) Cancel();
        RecordOutcome(verdict, message, measurements, compact);
    }

    // A walljump finishes at takeoff, but its height is only known at the peak.
    // Recording a delayed result must leave the next attempt alone.
    internal void RecordOutcome(string message, Measurements measurements, string? compact = null, bool merged = false) {
        if (!Tracked) return;
        var score = Timing.Evaluate(measurements);
        var verdict = score.HasValue ? Verdict.Good : Verdict.Observed;
        if (score?.Outside is { } error) {
            verdict = Verdict.Almost;
            message = Timing.Correction(error);
            compact = error.Metric == Metric.HeightAlignment ? message : Metrics.Label(error.Metric) + " late";
        }
        RecordOutcome(verdict, message, measurements, compact, merged);
    }

    internal void RecordOutcome(Verdict verdict, string message, Measurements measurements = default,
        string? compact = null, bool merged = false) {
        if (!Tracked) return;
        Hint = null;
        var result = new Result(technique, verdict, message, measurements, compact);
        History.Append(result);
        if (!merged) session.Publish(result);
    }
}
