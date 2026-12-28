using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

/// <summary>
/// An instruction for the journal and pins. A cue without a key describes a game event.
/// <see cref="Together"/> joins instructions that the player performs at the same time.
/// </summary>
internal readonly record struct Prompt(Control? Key, string? Caption = null, string Verb = "", bool Together = false) {
    internal string? EffectFrame { get; init; }
    internal string Label => Caption ?? Key?.Label ?? "";

    // A fresh instruction belongs to the end of its declaring pattern. Once assigned,
    // its confirmation moves with that pattern. Zero means the path has variable length.
    internal int? Position { get; init; }

    internal static IEnumerable<Prompt> Confirm(IEnumerable<Prompt> prompts, int? length) =>
        prompts.Select(p => p.Position is null ? p with { Position = length ?? 0 } : p);

    internal Prompt After(int? count) =>
        this with { Position = Position == 0 || count == null ? 0 : Position + count.Value };

    internal Prompt WithContext(string phrase) => this with { Caption = $"{Label} {phrase}" };
}
