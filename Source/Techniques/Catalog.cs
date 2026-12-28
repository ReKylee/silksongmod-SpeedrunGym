using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace SpeedrunGym.Techniques;

/// <summary>
/// Reads each technique declaration once when the plugin loads. Helper patterns stay out of the journal.
/// </summary>
internal static class Catalog {
    internal static IReadOnlyList<Technique> All { get; }

    static Catalog() {
        const BindingFlags fields = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
        var entries = typeof(Catalog).Assembly.GetTypes()
            .Where(type => type.IsAbstract && type.IsSealed)
            .SelectMany(type => type.GetFields(fields))
            .Where(field => field.IsInitOnly && field.FieldType == typeof(Technique))
            .Select(field => (Technique)field.GetValue(null)!)
            .OrderBy(entry => entry.Category)
            .ThenBy(entry => entry.Group, StringComparer.Ordinal)
            .ThenBy(entry => entry.Name, StringComparer.Ordinal)
            .ToArray();

        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries) {
            if (!ids.Add(entry.Id) || entry.Id.Contains('/'))
                throw new InvalidOperationException($"Invalid or duplicate technique ID '{entry.Id}'.");
            if (entry.Sequences.Count == 0)
                throw new InvalidOperationException($"{entry.Id} needs a playable sequence.");

            var labels = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sequence in entry.Sequences) {
                if (!labels.Add(sequence.Label) || entry.Sequences.Count > 1 && string.IsNullOrWhiteSpace(sequence.Label))
                    throw new InvalidOperationException($"{entry.Id} needs distinct sequence names.");
            }
        }
        All = Array.AsReadOnly(entries);
    }
}
