using System;
using System.Collections.Generic;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Practice;

/// <summary>
/// The grade and feedback shown at the time of an attempt. Adjusting a margin leaves this record intact.
/// </summary>
internal sealed record Result(Technique Technique, Sequence Sequence, Outcome Outcome, IReadOnlyList<Feedback> Feedback);

/// <summary>
/// Keeps the variations of each technique together for the current session.
/// </summary>
internal sealed class History {
    private readonly Dictionary<string, AttemptHistory> attempts = new(StringComparer.Ordinal);

    internal event Action<Result>? Recorded;

    internal void Record(Result result) {
        this[result.Technique].Append(result);
        Report(result);
    }

    /// <summary>
    /// Reserve the result in play order. The rise can arrive after the player cleared history
    /// or a newer attempt reused the slot. Only publish a result that still belongs here.
    /// </summary>
    internal Action<float?> RecordWallJump(Result result) {
        var attempts = this[result.Technique];
        int slot = attempts.Append(result);
        return rise => {
            var updated = rise is { } measured
                ? result with { Feedback = [.. result.Feedback, new Feedback.Height("Walljump rise", measured)] }
                : result;
            if (attempts.TryReplace(slot, result, updated)) Report(updated);
        };
    }

    private void Report(Result result) => Recorded?.Invoke(result);

    internal AttemptHistory this[Technique technique] {
        get {
            if (attempts.TryGetValue(technique.Id, out var history)) return history;
            history = new AttemptHistory();
            attempts.Add(technique.Id, history);
            return history;
        }
    }
}

/// <summary>
/// Retains the last <see cref="Capacity"/> results in play order. Index zero is the oldest attempt.
/// </summary>
internal sealed class AttemptHistory {
    internal const int Capacity = 128;
    private Result[] entries = [];
    private int start;

    internal int Count { get; private set; }

    internal Result this[int index] => (uint)index < Count
        ? entries[(start + index) % Capacity]
        : throw new ArgumentOutOfRangeException(nameof(index));

    internal int Append(Result result) {
        // Browsing a technique opens its history before it has any results.
        if (entries.Length == 0) entries = new Result[Capacity];
        int slot = (start + Count) % Capacity;
        entries[slot] = result;
        if (Count < Capacity) Count++;
        else start = (start + 1) % Capacity;
        return slot;
    }

    // Clear or eviction may have replaced this attempt with an identical result.
    internal bool TryReplace(int slot, Result original, Result updated) {
        if (!ReferenceEquals(entries[slot], original)) return false;
        entries[slot] = updated;
        return true;
    }

    internal void Clear() {
        Array.Clear(entries, 0, entries.Length);
        Count = start = 0;
    }
}
