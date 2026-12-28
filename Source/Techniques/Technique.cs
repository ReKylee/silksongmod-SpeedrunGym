using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;

namespace SpeedrunGym.Techniques;

internal enum Category { Movement, Combat, InputTiming }

/// <summary>
/// Doorway techniques keep their pin visible. Only an attempt that starts before
/// the exit can carry captures across it.
/// </summary>
internal enum RoomScope { WithinRoom, OnEntry, AcrossExit }

/// <summary>
/// A playable variation. The saved pin uses <see cref="Technique.Id"/> and
/// <see cref="Sequence.Key"/> so changing the journal text preserves the selection.
/// </summary>
internal readonly record struct Selection(Technique Technique, Sequence Sequence) {
    internal string Key => Sequence.Key.Length == 0 ? Technique.Id : $"{Technique.Id}/{Sequence.Key}";
}

/// <summary>
/// One entry in the journal. Tracking applies to the whole technique, while a player pins one
/// of its <see cref="Sequences"/>. The entry contains no player settings or attempt state.
/// </summary>
internal sealed class Technique(string id, string configKey, Category category, string group, string icon,
    IReadOnlyList<Sequence> sequences, string description, string target) {
    /// <summary>
    /// Stable identifier used in saved pins, including pins for the first variation.
    /// </summary>
    internal string Id { get; } = id;

    /// <summary>
    /// The original short name identifies the player's config section. Keep it stable
    /// and set <see cref="ShortName"/> or <see cref="Name"/> to change the displayed text.
    /// </summary>
    internal string ConfigKey { get; } = configKey;
    internal string ShortName { get; init; } = configKey;
    internal string Name { get => field ?? ShortName; init; }
    internal Category Category { get; } = category;
    internal string Group { get; } = group;
    internal string Icon { get; } = icon;
    internal IReadOnlyList<Sequence> Sequences { get; } = sequences;
    internal string Description { get; } = description;
    internal string Target { get; } = target;
    internal string Aliases { get; init; } = "";
    internal string SearchText => $"{Name} {ShortName} {Aliases} {Group} {Description}";
    internal float? DefaultMarginMs { get; init; }
    internal float? DefaultLandingMarginMs { get; init; }
    internal RoomScope Rooms { get; init; }

    /// <summary>
    /// Checks the current equipment and game version when the journal opens this entry.
    /// Returns <see langword="null"/> when no warning applies.
    /// </summary>
    internal Func<string?>? AvailabilityWarning { get; init; }

    /// <summary>
    /// Optional journal hint while a player is learning the sequence. Receives the remaining action count.
    /// </summary>
    internal Func<int, string>? WaitingHint { get; init; }
    internal IReadOnlyList<Resource> Resources { get; init; } = [];
}

/// <summary>
/// A named way to perform the technique. The pattern keeps its typed captures for reuse and
/// supplies the prompts in the same order as its inputs. A follow-through shows what to
/// play after the scored action. Its inputs never light up without confirmation.
/// </summary>
internal sealed class Sequence(IPattern pattern, string key = "", IPattern? followThrough = null) {
    /// <summary>
    /// Stable suffix of the saved pin. Existing variations use their original labels.
    /// Set <see cref="Label"/> to rename a variation without changing its key.
    /// </summary>
    internal string Key { get; } = key;
    internal string Label { get; init; } = key;
    internal IPattern Pattern { get; } = pattern;
    internal int? Length => Pattern.Length;
    internal IReadOnlyList<Prompt> Prompts { get; } = followThrough is null
        ? pattern.Prompts.ToArray()
        : Continue(pattern, followThrough);

    private static List<Prompt> Continue(IPattern opener, IPattern continuation) {
        var inputs = opener.Prompts.ToList();
        foreach (var next in continuation.Prompts) {
            var cue = next with { Position = null };
            // Holding the button we just pressed is one continuous input.
            if (inputs.Count > 0 && inputs[^1] is { Key: { } key, Position: int position } last
                && last == (key.Press with { Position = position }) && cue == key.Hold)
                inputs[^1] = cue with { Position = position };
            else
                inputs.Add(cue);
        }
        return inputs;
    }
}
