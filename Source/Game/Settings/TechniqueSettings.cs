using BepInEx.Configuration;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Game;

/// <summary>
/// Variations share their technique's switches and timing margins.
/// A missing margin means that the technique does not grade that interval.
/// </summary>
internal sealed class TechniqueSettings {
    internal const string SectionPrefix = "Technique - ";
    internal static readonly AcceptableValueRange<float> MarginRange = new(0, 250);
    internal ConfigEntry<bool> Enabled { get; }
    internal ConfigEntry<float>? MarginMs { get; }
    internal ConfigEntry<float>? LandingMarginMs { get; }

    internal TechniqueSettings(ConfigFile file, Technique entry, bool enabled) {
        string section = SectionPrefix + entry.ShortName;
        Enabled = file.Bind(section, "Enabled", enabled, entry.Description);
        MarginMs = Margin("Input margin in ms", entry.DefaultMarginMs);
        LandingMarginMs = Margin("Landing margin in ms", entry.DefaultLandingMarginMs);

        ConfigEntry<float>? Margin(string name, float? ms) => ms is { } value
            ? file.Bind(section, name, value,
                new ConfigDescription("Allowed timing error in milliseconds.", MarginRange))
            : null;
    }
}
