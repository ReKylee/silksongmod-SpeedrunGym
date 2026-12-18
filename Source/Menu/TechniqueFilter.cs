using System;

namespace SpeedrunGym.Source.Menu;

// Count both views against the same search, even when only enabled rows are visible.
internal struct TechniqueFilter(string query, bool enabledOnly) {
    private readonly string[] terms = query.Split([' ', '\t', '\n', '-', '/'], StringSplitOptions.RemoveEmptyEntries);
    internal int All { get; private set; }
    internal int Enabled { get; private set; }
    internal readonly int Visible => enabledOnly ? Enabled : All;

    internal bool Include(string name, string alias, string group, string description, bool enabled) {
        foreach (string term in terms) {
            if (name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0
                && alias.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0
                && group.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0
                && description.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) return false;
        }
        All++;
        if (enabled) Enabled++;
        return enabled || !enabledOnly;
    }
}
