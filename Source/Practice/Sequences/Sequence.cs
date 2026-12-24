using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Practice.Sequences;

// Identity and read-only state. See also:
//   Sequence.Wiring.cs   building steps, listening to signals, connecting
//   Sequence.Attempt.cs  the lifecycle of the current attempt
//   Sequence.Results.cs  judging and publishing results
internal sealed partial class Sequence : ISequence {
    private readonly PracticeSession session;
    private readonly List<Step> steps = [];
    private readonly int timeoutMs;
    private readonly Ability prerequisites;

    Sequence ISequence.Sequence => this;

    internal Technique? Technique { get; }
    internal string Id { get; }
    internal string Label { get; }
    internal IReadOnlyList<Step> Steps => steps;
    internal Ability Missing => Requires & ~session.Abilities;
    internal bool IsRoot => source == null;
    internal Tick Now => session.Now;

    private Ability Requires => steps.Count == 0 ? prerequisites : steps[^1].Requires;

    internal Sequence(PracticeSession session, Technique? technique, string id, string label, Ability requires, int timeoutMs) {
        this.session = session;
        this.timeoutMs = timeoutMs;
        Technique = technique;
        Id = QualifyId(technique, id);
        Label = label;
        prerequisites = requires;
    }

    private static string QualifyId(Technique? technique, string id) => technique switch {
        null => "",
        _ when id.Length == 0 => technique.Id,
        _ => $"{technique.Id}/{id}",
    };
}
