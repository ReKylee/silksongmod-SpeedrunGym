using System.Collections.Generic;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice.Sequences;

namespace SpeedrunGym.Practice;

internal sealed class Technique {
    private readonly List<Sequence> sequences = [];
    private AttemptHistory? history;
    private Sequence? hintOwner;

    internal string Id { get; }
    internal string Name { get; private set; }
    internal string ShortName { get; }
    internal Category Category { get; }
    internal string Group { get; private set; } = "";
    internal TechniqueIcon? Icon { get; private set; }
    internal string Description { get; private set; } = "";
    internal string Target { get; private set; } = "";
    internal string SearchText { get; private set; } = "";
    internal IReadOnlyList<Resource> Resources { get; private set; } = [];
    internal IReadOnlyList<Sequence> Sequences => sequences;
    internal bool ShowDuringTransition { get; private set; }
    internal bool EnabledByDefault { get; private set; }
    internal TimingRule Timing { get; } = new();
    internal AttemptHistory History => history ??= new();
    internal string? Hint { get; private set; }
    internal bool Enabled { get; set; }
    internal bool Tracked => sequences.Exists(static sequence => sequence.Tracked);
    internal Sequence Preferred => sequences.Find(static sequence => sequence.Missing == Ability.None) ?? sequences[0];
    internal Ability Missing => Preferred.Missing;

    internal void SetHint(Sequence sequence, string? hint) {
        if (hint != null) {
            hintOwner = sequence;
            Hint = hint;
            return;
        }
        if (hintOwner != sequence) return;

        hintOwner = null;
        Hint = null;
        foreach (var active in sequences) {
            if (!active.Running || active.Hint is not { } current) continue;
            hintOwner = active;
            Hint = current;
        }
    }

    private Technique(Category category, string id, string shortName) {
        Category = category;
        Id = id;
        ShortName = Name = shortName;
    }

    internal sealed class Builder(PracticeSession session, Category category, string id, string title) {
        private readonly Technique technique = new(category, id, title);
        private string? aliases;

        internal Builder Group(string group, TechniqueIcon icon) {
            technique.Group = group;
            technique.Icon = icon;
            return this;
        }

        internal Builder Name(string name) { technique.Name = name; return this; }
        internal Builder Describe(string description) { technique.Description = description; return this; }
        internal Builder Target(string target) { technique.Target = target; return this; }
        internal Builder Aliases(string terms) { aliases = terms; return this; }
        internal Builder Resources(params Resource[] links) { technique.Resources = links; return this; }
        internal Builder Margin(float ms) { technique.Timing.InputMs = ms; return this; }
        internal Builder Score(Metric metric, string correction) {
            technique.Timing.Require(metric, correction);
            return this;
        }

        internal Builder Landing(Metric metric, float marginMs, string early, string late) {
            technique.Timing.Landing(metric, marginMs, early, late);
            session.LandingTiming = technique.Timing;
            return this;
        }

        internal Builder EnabledByDefault() { technique.EnabledByDefault = true; return this; }
        internal Builder DuringTransitions() { technique.ShowDuringTransition = true; return this; }

        internal Sequence Sequence(string id = "", string label = "", Ability requires = Ability.None, int timeoutMs = 0) {
            if (technique.sequences.Count == 0) {
                technique.SearchText = $"{technique.Name} {technique.ShortName} {aliases} {technique.Group} {technique.Description}";
                session.Add(technique);
            }
            var sequence = session.Sequence(timeoutMs, requires, technique, id, label);
            technique.sequences.Add(sequence);
            return sequence;
        }
    }

    internal void ClearHistory() {
        history?.Clear();
        foreach (var sequence in sequences) sequence.SetHint(null);
    }
}
