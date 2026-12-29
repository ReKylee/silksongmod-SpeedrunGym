using BepInEx.Configuration;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Configuration;

/// <summary>
/// Variations share their technique's switches and timing margins.
/// The journal offers a slider only when the technique supplies a default.
/// </summary>
internal sealed class TechniqueSettings {
    internal static readonly AcceptableValueRange<float> MarginRange = new(0, 250);
    internal ConfigEntry<bool> Enabled { get; }
    internal ConfigEntry<float>? MarginMs { get; }
    internal ConfigEntry<float>? LandingMarginMs { get; }

    internal TechniqueSettings(ConfigFile file, Technique entry) {
        string section = "Technique - " + entry.ConfigKey;
        Enabled = file.Bind(section, "Enabled", entry == Catalog.Default.Technique, Settings.Practice(entry.Description));
        MarginMs = Margin("Input margin in ms", entry.DefaultMarginMs);
        LandingMarginMs = Margin("Landing margin in ms", entry.DefaultLandingMarginMs);

        ConfigEntry<float>? Margin(string name, float? ms) => ms is { } value
            ? file.Bind(section, name, value,
                Settings.Practice("Allowed timing error in milliseconds.", MarginRange))
            : null;
    }
}
