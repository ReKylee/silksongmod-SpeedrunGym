using System;

namespace SpeedrunGym.Gameplay;

[Flags]
internal enum Ability {
    None = 0,
    Dash = 1 << 0,
    DownDash = 1 << 1,
    Downspike = 1 << 2,
    WallJump = 1 << 3,
    WallQueue = 1 << 4,
    WallReach = 1 << 5,
    Cloak = 1 << 6,
    DoubleJump = 1 << 7,
    Bind = 1 << 8,
    Clawline = 1 << 9,
    Circlet = 1 << 10,
    Silkspear = 1 << 11,
    Skill = 1 << 12,
    FleaBrew = 1 << 13
}

internal readonly struct GameVersion {
    private readonly bool? queueWithoutCloak;
    internal bool CircletTurnaround { get; }

    internal GameVersion(string version) {
        if (!Version.TryParse(version, out var release) || release.Major == 0 || release.Build < 0) return;
        CircletTurnaround = release < new Version(1, 0, 28891);
        queueWithoutCloak = release >= new Version(1, 0, 30000);
    }

    internal Ability WallJumps(bool hasCloak) {
        if (hasCloak || queueWithoutCloak == true) return Ability.WallJump | Ability.WallQueue | Ability.WallReach;
        // On an unknown release we can observe a real queue but cannot predict a miss.
        return queueWithoutCloak == false ? Ability.WallJump : Ability.WallJump | Ability.WallQueue;
    }
}

internal static class Abilities {
    internal static string Explain(Ability missing) {
        if ((missing & Ability.Dash) != 0) return "Learn Swift Step.";
        if ((missing & Ability.DownDash) != 0) return "Unequip the tool that replaces your down dash.";
        if ((missing & Ability.Downspike) != 0) return "Equip a crest with a downspike.";
        if ((missing & Ability.WallJump) != 0) return "Learn Cling Grip.";
        if ((missing & Ability.WallQueue) != 0) return "Queued walljumps require Drifter’s Cloak on this version.";
        if ((missing & Ability.WallReach) != 0) return "Only confirmed walljumps can be measured on this version.";
        if ((missing & Ability.Clawline) != 0) return "Clawline is unavailable with your current abilities or crest.";
        if ((missing & Ability.Cloak) != 0) return "Drifter’s Cloak is unavailable with your current abilities or crest.";
        if ((missing & Ability.DoubleJump) != 0) return "Double jump is unavailable with your current abilities or crest.";
        if ((missing & Ability.Bind) != 0) return "Binding is unavailable with this crest.";
        if ((missing & Ability.Circlet) != 0) return "Equip Sawtooth Circlet.";
        if ((missing & Ability.Silkspear) != 0) return "Equip Silkspear in the neutral skill slot.";
        if ((missing & Ability.Skill) != 0) return "Equip a Silk Skill.";
        if ((missing & Ability.FleaBrew) != 0) return "Equip Flea Brew.";
        return "";
    }
}
