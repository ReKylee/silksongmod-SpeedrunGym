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
            .ThenBy(entry => entry.Group, StringComparer.Ordinal)
            .ThenBy(entry => entry.Name, StringComparer.Ordinal)
            .ToArray();

        var sections = new HashSet<string>(StringComparer.Ordinal);
        var choices = new List<Selection>(entries.Length);
        foreach (var entry in entries) {
            if (entry.Sequences.Count == 0)
                throw new InvalidOperationException($"{entry.Id} needs a playable sequence.");
            if (string.IsNullOrWhiteSpace(entry.ConfigKey) || !sections.Add(entry.ConfigKey))
                throw new InvalidOperationException($"Invalid or duplicate technique config key '{entry.ConfigKey}'.");

            // Bare technique IDs also resolve older pins saved before variations were added.
            if (!ValidKey(entry.Id) || !pins.TryAdd(entry.Id, new Selection(entry, entry.Sequences[0])))
                throw new InvalidOperationException($"Invalid or duplicate technique ID '{entry.Id}'.");

            var labels = new HashSet<string>(StringComparer.Ordinal);
            foreach (var sequence in entry.Sequences) {
                var choice = new Selection(entry, sequence);
                if ((sequence.Key != "" || entry.Sequences.Count > 1) &&
                    (!ValidKey(sequence.Key) || !pins.TryAdd(choice.Key, choice)))
                    throw new InvalidOperationException($"Invalid or duplicate sequence key '{sequence.Key}' for {entry.Id}.");
                if (!labels.Add(sequence.Label) || entry.Sequences.Count > 1 && string.IsNullOrWhiteSpace(sequence.Label))
                    throw new InvalidOperationException($"{entry.Id} needs distinct sequence names.");
                choices.Add(choice);
            }
        }
        if (!pins.TryAdd("brew-movement", pins[TransBrew.Definition.Id]))
            throw new InvalidOperationException("The ID 'brew-movement' is reserved for saved Trans-Brew pins.");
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
