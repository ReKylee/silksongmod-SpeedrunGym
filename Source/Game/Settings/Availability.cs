using System;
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

    // Equipment can change between visits to the journal.
    private static HeroController? ActiveHero {
        get {
            var hero = HeroController.UnsafeInstance;
            return hero && hero.isActiveAndEnabled ? hero : null;
        }
    }

    internal static bool? HasDownspike {
        get {
            var config = ActiveHero?.Config;
            return config ? config!.DownSlashType == HeroControllerConfig.DownSlashTypes.DownSpike : null;
        }
    }

    internal static bool? HasCloak => ActiveHero?.playerData?.hasBrolly;
}
