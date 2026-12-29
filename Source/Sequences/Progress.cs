using System;
using System.Collections.Generic;
using R3;

namespace SpeedrunGym.Sequences;

/// <summary>
/// Read <see cref="Match"/> when <see cref="IsComplete"/> is true. A pin can finish
/// without a grade, and a missed follow-up can produce an <see cref="Outcome"/>
/// without a complete match.
/// </summary>
internal readonly record struct Progress<T>(int Done, int? Total, T? Match = default) {
    internal bool IsComplete => Done > 0 && Done == Total;
    internal Outcome? Outcome { get; private init; }
    internal IReadOnlyList<Feedback> Feedback { get; private init; } = [];

    internal Progress<T> Scored(List<Feedback>? report, Feedback? interruption) {
        if (interruption != null) (report ??= []).Add(interruption);
        IReadOnlyList<Feedback> items = report is null ? [] : report;
        return this with { Feedback = items, Outcome = Sequences.Feedback.Grade(items, interruption) };
    }
}

internal interface IProgressListener {
    IDisposable Listen<T>(Observable<Progress<T>> updates);
}
