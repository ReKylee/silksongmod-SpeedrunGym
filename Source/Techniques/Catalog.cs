using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SpeedrunGym.Techniques.Movement;

namespace SpeedrunGym.Techniques;

/// <summary>
/// Reads each technique declaration once when the plugin loads. Helper patterns stay out of the journal.
/// </summary>
internal static class Catalog {
    private static readonly Dictionary<string, Selection> pins = new(StringComparer.Ordinal);
    internal static IReadOnlyList<Technique> All { get; }
    internal static IReadOnlyList<Selection> Choices { get; }
    internal static Selection Default { get; }

    static Catalog() {
        const BindingFlags fields = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly;
        var entries = typeof(Catalog).Assembly.GetTypes()
            .Where(type => type.IsAbstract && type.IsSealed)
            .SelectMany(type => type.GetFields(fields))
            .Where(field => field.IsInitOnly && field.FieldType == typeof(Technique))
            .Select(field => (Technique)field.GetValue(null)!)
            .OrderBy(entry => entry.Category)
            .ThenBy(entry => entry.Group.Name, StringComparer.Ordinal)
            .ThenBy(entry => entry.Name, StringComparer.Ordinal)
            .ToArray();

        var sections = new HashSet<string>(StringComparer.Ordinal);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var choices = new List<Selection>(entries.Length);
        foreach (var entry in entries) {
            if (entry.Sequences.Count == 0)
                throw new InvalidOperationException($"{entry.Id} needs a playable sequence.");
            if (string.IsNullOrWhiteSpace(entry.ConfigKey) || !sections.Add(entry.ConfigKey))
                throw new InvalidOperationException($"Invalid or duplicate technique config key '{entry.ConfigKey}'.");

            if (!ValidKey(entry.Id) || !ids.Add(entry.Id))
                throw new InvalidOperationException($"Invalid or duplicate technique ID '{entry.Id}'.");

            foreach (var sequence in entry.Sequences) {
                if ((entry.Sequences.Count > 1 || sequence.Label.Length > 0) && !ValidKey(sequence.Label))
                    throw new InvalidOperationException($"Invalid sequence name '{sequence.Label}' for {entry.Id}.");
                var choice = new Selection(entry, sequence);
                if (!pins.TryAdd(choice.Key, choice))
                    throw new InvalidOperationException($"Duplicate sequence '{choice.Key}'.");
                choices.Add(choice);
            }
        }
        Default = pins[PogoDash.Definition.Id];
        All = Array.AsReadOnly(entries);
        Choices = choices.AsReadOnly();
    }

    private static bool ValidKey(string key) =>
        !string.IsNullOrWhiteSpace(key) && key.Trim() == key && !key.Contains('/');

    internal static Selection? Resolve(string? key) =>
        key != null && pins.TryGetValue(key, out var pin) ? pin : null;

    /// <summary>
    /// Continue in journal order, wrapping to the first enabled variation.
    /// If nothing is tracked, keep the current pin or use <see cref="Default"/>.
    /// </summary>
    internal static Selection Next(Selection? current, Func<Technique, bool> enabled) {
        Selection? first = null;
        bool pastCurrent = current == null;
        foreach (var choice in Choices) {
            if (enabled(choice.Technique)) {
                if (pastCurrent) return choice;
                first ??= choice;
            }
            if (choice == current) pastCurrent = true;
        }
        return first ?? current ?? Default;
    }
}
