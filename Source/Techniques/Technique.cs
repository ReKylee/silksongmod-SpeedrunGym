using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Techniques;

internal enum Requirement { None, Downspike, WalljumpQueue, CircletTurnaround }

internal sealed partial class Technique {
    private static List<Technique>? entries;
    internal static IReadOnlyList<Technique> All { get; }
    internal static Technique Default { get; }

    static Technique() {
        // Declarations in different partial files have no guaranteed initialization order.
        All = Array.AsReadOnly(entries!.OrderBy(entry => entry.Category).ThenBy(entry => entry.order)
            .ThenBy(entry => entry.Id, StringComparer.Ordinal).ToArray());
        Default = All.FirstOrDefault(entry => entry.EnabledByDefault) ?? All[0];
        entries = null;
    }

    private readonly int order;

    internal int Index { get; }
    internal Action<PracticeSession, TechniqueState> Compose { get; }
    internal Watch Watch { get; }
    internal Requirement Requires { get; }
    internal bool EnabledByDefault { get; }
    internal bool ShowDuringTransition { get; }
    internal string Id { get; }
    internal string Name { get; }
    internal string ShortName { get; }
    internal string Icon { get; }
    internal Category Category { get; }
    internal string Group { get; }
    internal string Description { get; }
    internal string Target { get; }
    internal string SearchText { get; }
    internal TimingRule Timing { get; }
    internal IReadOnlyList<Resource> Resources { get; }
    internal IReadOnlyList<Sequence> Inputs { get; }

    private Technique(string id, string shortName, Category category, string group, string icon, Watch watch, int order,
        (string Id, string Label, Group[] Groups)[] variations, string description, string target,
        Action<PracticeSession, TechniqueState> compose, TimingRule timing = default,
        string? name = null, string? aliases = null, Requirement requires = Requirement.None,
        bool showDuringTransition = false, bool enabledByDefault = false, Resource[]? resources = null) {
        this.order = order;
        EnabledByDefault = enabledByDefault;
        entries ??= [];
        Index = entries.Count;
        entries.Add(this);
        Compose = compose;
        Watch = watch;
        Requires = requires;
        ShowDuringTransition = showDuringTransition;
        Id = id;
        ShortName = shortName;
        Name = name ?? shortName;
        Group = group;
        Category = category;
        Icon = icon;
        Description = description;
        Target = target;
        SearchText = $"{Name} {shortName} {aliases} {group} {description}";
        Resources = Array.AsReadOnly(resources ?? []);
        var lines = new Sequence[variations.Length];
        for (int i = 0; i < lines.Length; i++)
            lines[i] = new Sequence(this, i, variations[i].Id, variations[i].Label, variations[i].Groups);
        Inputs = Array.AsReadOnly(lines);
        Timing = timing.Resolve(lines[0].Steps);
    }
}
