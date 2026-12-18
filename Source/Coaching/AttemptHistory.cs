using System;

namespace SpeedrunGym.Coaching;

internal enum CoachMetric { FollowUp, Attack, Dash, Jump, Direction, Release, Repress, HeightAlignment, Coyote, Circlet, DashToSwing }

internal readonly struct CoachMeasurement {
    internal CoachMeasurement(CoachMetric metric, double offsetMs) {
        Metric = metric;
        OffsetMs = offsetMs;
    }

    internal CoachMetric Metric { get; }
    internal double OffsetMs { get; }
    internal bool IsFinite => !double.IsNaN(OffsetMs) && !double.IsInfinity(OffsetMs);
    internal bool IsWithin(double marginMs) => Metric != CoachMetric.DashToSwing && IsFinite && Math.Abs(OffsetMs) <= Math.Max(0, marginMs);
}

internal readonly struct CoachAttempt {
    internal CoachAttempt(CoachVerdict verdict, string message, string? detail, CoachMeasurement? measurement,
        CoachMeasurement? secondaryMeasurement = null, CoachMeasurement? tertiaryMeasurement = null) {
        Verdict = verdict;
        Message = message;
        Detail = detail;
        Measurement = measurement is { IsFinite: true } ? measurement : null;
        SecondaryMeasurement = secondaryMeasurement is { IsFinite: true } ? secondaryMeasurement : null;
        TertiaryMeasurement = tertiaryMeasurement is { IsFinite: true } ? tertiaryMeasurement : null;
    }

    internal CoachVerdict Verdict { get; }
    internal string Message { get; }
    internal string? Detail { get; }
    internal CoachMeasurement? Measurement { get; }
    private CoachMeasurement? SecondaryMeasurement { get; }
    private CoachMeasurement? TertiaryMeasurement { get; }

    internal bool TryGetMeasurement(CoachMetric metric, out CoachMeasurement measurement) {
        if (Measurement is { } first && first.Metric == metric) { measurement = first; return true; }
        if (SecondaryMeasurement is { } second && second.Metric == metric) { measurement = second; return true; }
        if (TertiaryMeasurement is { } third && third.Metric == metric) { measurement = third; return true; }
        measurement = default;
        return false;
    }
}

internal readonly struct PracticeSummary {
    internal PracticeSummary(int good, int almost, int missed, int observed, int measured, int inMargin,
        double averageOffsetMs) {
        Good = good;
        Almost = almost;
        Missed = missed;
        Observed = observed;
        Measured = measured;
        InMargin = inMargin;
        AverageOffsetMs = averageOffsetMs;
    }

    internal int Good { get; }
    internal int Almost { get; }
    internal int Missed { get; }
    internal int Observed { get; }
    internal int Measured { get; }
    internal int InMargin { get; }
    internal double AverageOffsetMs { get; }
}

// Session history is bounded per technique and independent of toast visibility.
internal sealed class AttemptHistory {
    internal const int Capacity = 128;
    private readonly CoachAttempt[] attempts = new CoachAttempt[Capacity];
    private int next;
    internal int Count { get; private set; }
    internal int Revision { get; private set; }

    internal CoachAttempt this[int oldestFirstIndex] {
        get {
            if ((uint)oldestFirstIndex >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(oldestFirstIndex));
            return attempts[(next - Count + oldestFirstIndex + Capacity) % Capacity];
        }
    }

    internal void Record(CoachAttempt attempt) {
        attempts[next] = attempt;
        next = (next + 1) % Capacity;
        if (Count < Capacity) Count++;
        Revision++;
    }

    internal void Clear() {
        Array.Clear(attempts, 0, attempts.Length);
        next = Count = 0;
        Revision++;
    }

    internal PracticeSummary Summarize(CoachMetric metric, double marginMs) {
        int good = 0, almost = 0, missed = 0, observed = 0, measured = 0, inMargin = 0;
        double totalOffset = 0;
        for (int i = 0; i < Count; i++) {
            var attempt = this[i];
            switch (attempt.Verdict) {
                case CoachVerdict.Good: good++; break;
                case CoachVerdict.Almost: almost++; break;
                case CoachVerdict.Missed: missed++; break;
                default: observed++; break;
            }
            if (!attempt.TryGetMeasurement(metric, out var value)) continue;
            measured++;
            totalOffset += value.OffsetMs;
            if (value.IsWithin(marginMs)) inMargin++;
        }
        return new(good, almost, missed, observed, measured, inMargin, measured == 0 ? 0 : totalOffset / measured);
    }

    internal bool HasMetric(CoachMetric metric) {
        for (int i = 0; i < Count; i++)
            if (this[i].TryGetMeasurement(metric, out _)) return true;
        return false;
    }
}
