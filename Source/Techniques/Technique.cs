using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;

namespace SpeedrunGym.Techniques;

internal enum Category { Movement, Combat, InputTiming }

/// <summary>
/// Journal entries share a heading and its artwork. A technique can override its own illustration.
/// </summary>
internal sealed record TechniqueGroup(Category Category, string Name, string Icon) {
    internal static readonly TechniqueGroup Dashes = new(Category.Movement, "Dashes", "prompt_swiftstep");
    internal static readonly TechniqueGroup Jumps = new(Category.Movement, "Jumps", "Hornet_Double_Jump_Prompt");
    internal static readonly TechniqueGroup Pogos = new(Category.Movement, "Pogos", "prompt_hornet_umbrella");
    internal static readonly TechniqueGroup Tools = new(Category.Movement, "Tools", "Flea Brew");
    internal static readonly TechniqueGroup ClawlineMovement = new(Category.Movement, "Clawline", "prompt_hornet_needle_throw");

    internal static readonly TechniqueGroup ClawlineCombat = new(Category.Combat, "Clawline", "prompt_hornet_needle_throw");
    internal static readonly TechniqueGroup Needle = new(Category.Combat, "Needle", "prompt_nail_art");
    internal static readonly TechniqueGroup SawtoothCirclet = new(Category.Combat, "Sawtooth Circlet", "Brolly Spike");
    internal static readonly TechniqueGroup Silkspear = new(Category.Combat, "Silkspear", "Silk Spear");

    internal static readonly TechniqueGroup JumpInputs = new(Category.InputTiming, "Jump inputs", "Hornet_Double_Jump_Prompt");
    internal static readonly TechniqueGroup SkillInputs = new(Category.InputTiming, "Skill inputs", "Silk Spear");
}

/// <summary>
/// Which launches need a height measurement while a technique is tracked.
/// Jump repress also covers walljumps that were neither queued nor made from a slide.
/// </summary>
[Flags]
internal enum WallJumps {
    None = 0,
    Queued = 1 << 0,
    FromSlide = 1 << 1,
    Other = 1 << 2,
    All = Queued | FromSlide | Other
}

/// <summary>
/// Doorway techniques keep their pin visible. Only an attempt that starts before
/// the exit can carry captures across it.
/// </summary>
internal enum RoomScope { WithinRoom, OnEntry, AcrossExit }

/// <summary>
/// The journal and saved pins identify a variation by its technique and label.
/// </summary>
internal readonly record struct Selection(Technique Technique, Sequence Sequence) {
    internal string Key => Sequence.Label.Length == 0 ? Technique.Id : $"{Technique.Id}/{Sequence.Label}";
}

/// <summary>
/// One entry in the journal. Tracking applies to the whole technique, while a player pins one
/// of its <see cref="Sequences"/>. The entry contains no player settings or attempt state.
/// </summary>
internal sealed class Technique(string id, string configKey, TechniqueGroup group,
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
    internal TechniqueGroup Group { get; } = group;
    internal Category Category => Group.Category;
    internal string Icon { get => field ?? Group.Icon; init; }
    internal IReadOnlyList<Sequence> Sequences { get; } = sequences;
    internal string Description { get; } = description;
    internal string Target { get; } = target;
    internal string Aliases { get; init; } = "";
    internal string SearchText => $"{Name} {ShortName} {Aliases} {Group.Name} {Description}";
    internal float? DefaultMarginMs { get; init; }
    internal float? DefaultLandingMarginMs { get; init; }
    internal RoomScope Rooms { get; init; }
    internal bool ReportsStepGain { get; init; }
    internal WallJumps MeasureWallJumps { get; init; }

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
