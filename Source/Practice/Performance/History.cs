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

    internal void Append(Result result) {
        // Browsing a technique opens its history before it has any results.
        if (entries.Length == 0) entries = new Result[Capacity];
        entries[(start + Count) % Capacity] = result;
        if (Count < Capacity) Count++;
        else start = (start + 1) % Capacity;
    }

    internal void Clear() {
        Array.Clear(entries, 0, entries.Length);
        Count = start = 0;
    }
}
