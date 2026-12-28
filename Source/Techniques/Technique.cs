using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;

namespace SpeedrunGym.Techniques;

internal enum Category { Movement, Combat, InputTiming }

/// <summary>
/// One entry in the journal. Tracking applies to the whole technique, while a player pins one
/// of its <see cref="Sequences"/>. The entry contains no player settings or attempt state.
/// </summary>
internal sealed record Technique(string Id, string ShortName, Category Category, string Group, string Icon,
    IReadOnlyList<Sequence> Sequences, string Description, string Target) {
    internal string Name { get; init; } = ShortName;
    internal string Aliases { get; init; } = "";
    internal string SearchText => $"{Name} {ShortName} {Aliases} {Group} {Description}";
    internal float? DefaultMarginMs { get; init; }
    internal float? DefaultLandingMarginMs { get; init; }
    internal bool CrossesRooms { get; init; }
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
internal sealed class Sequence(IPattern pattern, string label = "", IPattern? followThrough = null) {
    internal string Label { get; } = label;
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
