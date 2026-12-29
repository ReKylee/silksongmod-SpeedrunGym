using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using SpeedrunGym.Techniques;
using UnityEngine;

namespace SpeedrunGym.Configuration;

internal enum StripPosition { TopCenter, BottomCenter, BottomLeft, BottomRight }
internal enum ToastPlacement { TopRight, World, Both }
internal enum WallHeightMode { Off, WithTiming, EveryWallJump, LinesOnly }
internal enum StepJumpMode { Off, EveryJump, OnlyStepjump, WarnNonStepjump }
internal enum RulerSide { Behind, FacingSide, Left, Right }
internal enum SpeedMeasurement { Horizontal, Total }
internal enum SpeedometerPosition { BottomRight, BottomLeft }
internal enum DummyContactDamage { Off, EffectOnly, Damage }
internal enum CrawMode { Normal, Early, Late1, Late2 }

internal sealed class Settings(ConfigFile file) {
    private const string Feedback = "Feedback";
    private const string Pins = "Pinned inputs";
    private const string Height = "Practice - Height";
    private const string Dummy = "Practice - Dummy";

    private readonly Dictionary<Technique, TechniqueSettings> techniques = Catalog.All.ToDictionary(
        entry => entry, entry => new TechniqueSettings(file, entry));

    internal TechniqueSettings this[Technique entry] => techniques[entry];

    /// <summary>
    /// Tag a binding when changing it affects which actions we observe or how we grade them.
    /// BepInEx keeps the tag on the entry without writing it to the player's config.
    /// </summary>
    internal static ConfigDescription Practice(string description = "", AcceptableValueBase? range = null) =>
        new(description, range, practiceTag);

    private static readonly object practiceTag = new();

    internal static bool AffectsPractice(ConfigEntryBase entry) =>
        Array.IndexOf(entry.Description.Tags, practiceTag) >= 0;

    internal ConfigEntry<bool> Enabled { get; } = file.Bind("Tracking", "Enabled", true, Practice());
    internal ConfigEntry<KeyboardShortcut> MenuShortcut { get; } =
        file.Bind("Menu", "Open menu shortcut", new KeyboardShortcut(KeyCode.F8));

    internal ConfigEntry<bool> ShowGood { get; } = file.Bind(Feedback, "Show good attempts", true);
    internal ConfigEntry<bool> ShowObserved { get; } = file.Bind(Feedback, "Show ungraded observations", true, Practice());
    internal ConfigEntry<bool> ShowTiming { get; } = file.Bind(Feedback, "Show timing details", true);
    internal ConfigEntry<bool> ShowFrames { get; } = file.Bind(Feedback, "Include observed frames", false);
    internal ConfigEntry<ToastPlacement> Placement { get; } = file.Bind(Feedback, "Position", ToastPlacement.TopRight);
    internal ConfigEntry<bool> LastThree { get; } = file.Bind(Feedback, "Last three", true);
    internal ConfigEntry<float> Duration { get; } = file.Bind(Feedback, "Display time in seconds", 3f,
        new ConfigDescription("Display time in seconds", new AcceptableValueRange<float>(1, 10)));

    internal ConfigEntry<string> PinId { get; } = file.Bind(Pins, "Sequence", "", Practice());
    internal ConfigEntry<bool> PinEnabled { get; } = file.Bind(Pins, "Show inputs", false, Practice());
    internal ConfigEntry<StripPosition> PinPosition { get; } = file.Bind(Pins, "Position", StripPosition.TopCenter);
    internal ConfigEntry<float> BackgroundOpacity { get; } = file.Bind(Pins, "Background opacity", 0f,
        new ConfigDescription("Background opacity", new AcceptableValueRange<float>(0, 100)));
    internal ConfigEntry<KeyboardShortcut> TogglePin { get; } = file.Bind(Pins, "Toggle inputs", KeyboardShortcut.Empty);
    internal ConfigEntry<KeyboardShortcut> NextPin { get; } = file.Bind(Pins, "Next sequence", KeyboardShortcut.Empty);

    internal ConfigEntry<RulerSide> Side { get; } = file.Bind(Height, "Ruler side", RulerSide.Behind);
    internal ConfigEntry<bool> AlwaysShowLines { get; } = file.Bind(Height, "Always show lines", false);
    internal ConfigEntry<bool> ShowCloak { get; } = file.Bind(Height, "Cloak repress", true, Practice());
    internal ConfigEntry<bool> ShowHead { get; } = file.Bind(Height, "Show head", true);
    internal ConfigEntry<bool> ShowPrevious { get; } = file.Bind(Height, "Show previous", true);
    internal ConfigEntry<bool> GroundGuide { get; } = file.Bind(Height, "Ground jumps", false, Practice());
    internal ConfigEntry<bool> SprintGuide { get; } = file.Bind(Height, "Sprint jumps", false, Practice());
    internal ConfigEntry<bool> PogoGuide { get; } = file.Bind(Height, "Neutral pogos", false, Practice());
    internal ConfigEntry<WallHeightMode> WallHeight { get; } =
        file.Bind(Height, "Walljump height", WallHeightMode.WithTiming, Practice());
    internal ConfigEntry<StepJumpMode> StepHeight { get; } =
        file.Bind(Height, "Stepjump gain", StepJumpMode.Off, Practice());

    internal ConfigEntry<bool> SpeedEnabled { get; } = file.Bind("Speedometer", "Show speedometer", false);
    internal ConfigEntry<SpeedometerPosition> SpeedPosition { get; } =
        file.Bind("Speedometer", "Position", SpeedometerPosition.BottomRight);
    internal ConfigEntry<SpeedMeasurement> SpeedMode { get; } =
        file.Bind("Speedometer", "Measurement", SpeedMeasurement.Horizontal);

    internal ConfigEntry<KeyboardShortcut> SpawnShortcut { get; } =
        file.Bind(Dummy, "Spawn dummy shortcut", KeyboardShortcut.Empty);
    internal ConfigEntry<KeyboardShortcut> ClearShortcut { get; } =
        file.Bind(Dummy, "Clear dummies shortcut", KeyboardShortcut.Empty);
    internal ConfigEntry<DummyContactDamage> ContactDamage { get; } =
        file.Bind(Dummy, "Contact damage", DummyContactDamage.EffectOnly);
    internal ConfigEntry<bool> TakeKnockback { get; } = file.Bind(Dummy, "Dummy knockback", false);
    internal ConfigEntry<CrawMode> Craw { get; } = file.Bind("Practice - Craw", "Dive timing", CrawMode.Normal);
    internal ConfigEntry<bool> TintEnabled { get; } = file.Bind("Practice - Visibility", "Tint unhittable enemies", false);
    internal ConfigEntry<Color> TintColor { get; } =
        file.Bind("Practice - Visibility", "Unhittable tint color", new Color(.3f, .3f, 1f, .5f));

    /// <summary>
    /// Enabling all techniques resumes tracking. Clearing the selection leaves the pin and tools alone.
    /// </summary>
    internal void SetAll(bool enabled) {
        if (enabled) Enabled.Value = true;
        foreach (var entry in techniques.Values) entry.Enabled.Value = enabled;
    }

    private Selection? selected;
    private string? cachedKey;

    internal Selection? Pinned => PinEnabled.Value ? ReadPin() : null;

    // A hidden pin is still the starting point for Next. Choose a default only
    // when the player actually shows the strip without a saved selection.
    private Selection? ReadPin() {
        var key = PinId.Value;
        if (cachedKey != key) {
            cachedKey = key;
            selected = Catalog.Resolve(key);
        }
        if (selected == null && PinEnabled.Value) selected = Catalog.Next(null, IsTracked);
        return selected;
    }

    private bool IsTracked(Technique technique) => this[technique].Enabled.Value;

    internal void SelectPin(Selection pin) {
        bool show = Pinned != pin;
        Remember(pin);
        PinEnabled.Value = show;
    }

    internal void CyclePin() {
        Remember(Catalog.Next(ReadPin(), IsTracked));
        PinEnabled.Value = true;
    }

    private void Remember(Selection pin) {
        selected = pin;
        cachedKey = pin.Key;
        PinId.Value = cachedKey;
    }
}
