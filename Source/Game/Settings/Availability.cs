using System;
using SpeedrunGym.Techniques;
using SpeedrunGym.Techniques.Combat;
using SpeedrunGym.Techniques.Movement;
using UnityEngine;

namespace SpeedrunGym.Game;

internal static class Availability {
    private static readonly Version? installed = Version.TryParse(Application.version, out var version) ? version : null;

    /// <summary>
    /// Whether both sides of the Circlet can hit the same target during a turn.
    /// An unknown game version leaves this value <see langword="null"/>.
    /// </summary>
    internal static bool? CircletTurnaround { get; } = installed == null ? null : installed < new Version(1, 0, 28891);

    internal static readonly bool? CloaklessQueue = installed == null ? null : installed >= new Version(1, 0, 30000);

    /// <summary>
    /// Explains a known restriction in the journal. Returns <see langword="null"/> when
    /// <paramref name="technique"/> needs no warning. Equipment can change between visits.
    /// </summary>
    internal static string? Reason(Technique technique) {
        if (technique == SawtoothTurnaround.Definition) return CircletTurnaround switch {
            false => "The extra hit is unavailable on this version.",
            null => "Extra hit support is unknown on this version.",
            true => null
        };

        var hero = HeroController.UnsafeInstance;
        if (!hero || !hero.isActiveAndEnabled) return null;
        if ((technique == NeutralPogo.Definition || technique == PogoDash.Definition) &&
            hero.Config && hero.Config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike)
            return "Equip a crest with a downspike to practice this pogo.";

        if (technique != QueuedWallJump.Definition || hero.playerData == null || hero.playerData.hasBrolly) return null;
        return CloaklessQueue switch {
            false => "Queued walljumps require Drifter's Cloak on this version.",
            null => "Without Drifter's Cloak, only confirmed walljumps can be measured.",
            true => null
        };
    }
}
