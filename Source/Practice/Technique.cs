using System.Collections.Generic;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice.Sequences;

namespace SpeedrunGym.Practice;

internal sealed class Technique {
    private readonly List<Sequence> sequences = [];
    private AttemptHistory? history;
    private readonly PracticeSession session;

    internal string Id { get; }
    internal string Name { get; private set; }
    internal string ShortName { get; }
    internal Category Category { get; }
    internal string Group { get; private set; } = "";
    internal string Icon { get; private set; } = "";
    internal string Description { get; private set; } = "";
    internal string Target { get; private set; } = "";
    internal string SearchText { get; private set; } = "";
    internal IReadOnlyList<Resource> Resources { get; private set; } = [];
    internal IReadOnlyList<Sequence> Inputs => sequences;
    internal bool ShowDuringTransition { get; private set; }
    internal bool EnabledByDefault { get; private set; }
    internal TimingRule Timing { get; } = new();
    internal AttemptHistory History => history ??= new();
    internal string? Hint { get; set; }
    internal bool Enabled { get; set; }
    internal bool Tracked => sequences.Exists(static route => route.Tracked);
    internal Sequence Preferred => sequences.Find(static line => line.Missing == Ability.None) ?? sequences[0];
    internal Ability Missing => Preferred.Missing;

    private Technique(PracticeSession session, Category category, string id, string shortName) {
        this.session = session;
        Category = category;
        Id = id;
        ShortName = Name = shortName;
    }

    internal sealed class Builder(PracticeSession session, Category category, string id, string title) {
        private readonly Technique entry = new(session, category, id, title);
        private string? aliases;

        internal Builder Group(string group, string icon) {
            entry.Group = group;
            entry.Icon = icon;
            return this;
        }

        internal Builder Name(string name) { entry.Name = name; return this; }
        internal Builder Describe(string description) { entry.Description = description; return this; }
        internal Builder Target(string target) { entry.Target = target; return this; }
        internal Builder Aliases(string terms) { aliases = terms; return this; }
        internal Builder Resources(params Resource[] links) { entry.Resources = links; return this; }
        internal Builder Margin(float ms) { entry.Timing.InputMs = ms; return this; }
        internal Builder Score(Metric metric, string correction) {
            entry.Timing.Require(metric, correction);
            return this;
        }

        internal Builder Landing(Metric metric, float marginMs, string early, string late) {
            entry.Timing.Landing(metric, marginMs, early, late);
            entry.session.LandingTiming = entry.Timing;
            return this;
        }

        internal Builder EnabledByDefault() { entry.EnabledByDefault = true; return this; }
        internal Builder DuringTransitions() { entry.ShowDuringTransition = true; return this; }

        internal Sequence Route(string id = "", string label = "", Ability requires = Ability.None, int timeoutMs = 0) {
            if (entry.sequences.Count == 0) {
                entry.SearchText = $"{entry.Name} {entry.ShortName} {aliases} {entry.Group} {entry.Description}";
                entry.session.Add(entry);
            }
            var route = entry.session.Sequence(timeoutMs, requires, entry, id, label);
            entry.sequences.Add(route);
            return route;
        }
    }

    internal void ClearHistory() {
        history?.Clear();
        Hint = null;
    }
}
