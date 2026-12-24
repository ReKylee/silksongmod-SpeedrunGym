using System;
using System.Reflection;

namespace SpeedrunGym.Practice;

internal enum Support { Unknown, Supported, Unsupported }

internal readonly struct GameCapabilities {
    internal Support CircletTurnaround { get; }
    internal Support CloaklessWalljumpQueue { get; }
    internal MethodInfo? DamageToggle { get; }

    internal GameCapabilities(string version, MethodInfo? toggle = null) {
        DamageToggle = toggle;
        CircletTurnaround = CloaklessWalljumpQueue = Support.Unknown;
        if (!Version.TryParse(version, out var installed)) return;
        CircletTurnaround = installed < new Version(1, 0, 28891) ? Support.Supported : Support.Unsupported;
        CloaklessWalljumpQueue = installed >= new Version(1, 0, 30000) ? Support.Supported : Support.Unsupported;
    }
}
