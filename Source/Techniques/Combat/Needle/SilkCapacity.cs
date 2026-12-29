using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Combat;

internal static class SilkCapacity {
    private static readonly TimeSpan HitWindow = TimeSpan.FromMilliseconds(800);

    internal static readonly Pattern<(Game.Cast Cast, Game.SilkHit Hit)> Sequence = (
        from spend in (Casts | SilkHit).OfType<Game.Cast>(cast => cast.FullSpool, otherwise: Explain) with {
            Prompts = [new(null, "full spool"), .. Casts.Prompts]
        }
        // A swing can miss. Only a silk-generating hit confirms that spending made room.
        from hit in SilkHit.Where(hit => !hit.FullSpool, otherwise: Explain) with { Prompts = Slash.Prompts }
        select (spend, hit)
    ) with {
        Timeout = HitWindow
    };

    private static Feedback? Explain(Game.GameEvent action) =>
        action is Game.SilkHit { FullSpool: true, SkillEquipped: true }
            ? new Correction("Full spool. This hit gave you no silk.", "Cast a Silk Skill before the next hit.")
            : null;

    internal static readonly Technique Definition = new(
        "silk-capacity", "Silk capacity", TechniqueGroup.Needle,
        [new(Sequence)],
        "When the spool is full, hits give no silk. Cast a Silk Skill before your next hit to make room.",
        "Spend silk before the next hit at full capacity.") {
        Icon = "prompt_silkheart"
    };
}
