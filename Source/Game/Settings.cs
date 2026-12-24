using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Game;

internal enum StripPosition { TopCenter, BottomCenter, BottomLeft, BottomRight }
internal enum ToastPlacement { TopRight, World, Both }
internal enum SpeedMeasurement { Horizontal, Total }
internal enum SpeedometerPosition { BottomRight, BottomLeft }
internal enum DummyContactDamage { Off, EffectOnly, Damage }
internal enum CrawMode { Normal, Early, Late1, Late2 }

internal sealed class TechniqueSettings {
    internal ConfigEntry<bool> Enabled { get; }
    internal ConfigEntry<float>? MarginMs { get; }
    internal ConfigEntry<float>? LandingMarginMs { get; }

    internal TechniqueSettings(ConfigFile file, Technique entry) {
        string section = "Technique - " + entry.ShortName;
        Enabled = file.Bind(section, "Enabled", entry.EnabledByDefault, entry.Description);
        MarginMs = Margin("Input", entry.Timing.InputMs);
        LandingMarginMs = Margin("Landing", entry.Timing.LandingMs);

        ConfigEntry<float>? Margin(string name, float? ms) => ms is { } value
            ? file.Bind(section, name + " margin in ms", value,
                new ConfigDescription("Allowed timing error in milliseconds.", new AcceptableValueRange<float>(0, 250)))
            : null;
    }
}

internal sealed class Settings {
    private readonly Dictionary<string, Sequence> sequences = new();

    private void ApplyPin() {
        if (!PinEnabled.Value) session.Progress.Select(null);
        else session.Progress.Select(sequences.TryGetValue(PinId.Value, out var sequence) ? sequence : Next(null));
    }

    private Sequence Next(Sequence? after) {
        Sequence? first = null;
        bool found = after == null;
        foreach (var item in Technique.All) {
            foreach (var variation in item.Inputs) {
                if (this[item].Enabled.Value) {
                    first ??= variation;
                    if (found) return variation;
                }
                if (variation == after) found = true;
            }
        }
        return first ?? after ?? Technique.Default.Inputs[0];
    }

    internal void CyclePin() {
        if (PinEnabled.Value) PinId.Value = Next(session.Progress.Selected).Id;
        else PinEnabled.Value = true;
    }

    internal void SelectPin(Sequence sequence) {
        bool pin = session.Progress.Selected != sequence;
        PinId.Value = sequence.Id;
        PinEnabled.Value = pin;
    }

    private readonly Dictionary<ConfigEntryBase, Technique> owners = new();
    private bool changingSelection;
    private readonly PracticeSession session;

    internal void SetAll(bool enabled) {
        changingSelection = true;
        try {
            if (enabled) Enabled.Value = true;
            foreach (var item in techniques) item.Enabled.Value = enabled;
        } finally {
            changingSelection = false;
            SelectDefaultPin();
        }
    }

    private void SelectDefaultPin() {
        if (PinEnabled.Value && !sequences.ContainsKey(PinId.Value)) session.Progress.Select(Next(null));
    }

    private void Apply(Technique key) {
        var item = this[key];
        session[key].Configure(item.Enabled.Value, item.MarginMs?.Value, item.LandingMarginMs?.Value);
    }

    // A change to timing or appearance never needs to reconfigure the input sampler.
    internal bool Update(ConfigEntryBase entry) {
        if (owners.TryGetValue(entry, out var key)) {
            Apply(key);
            if (entry != this[key].Enabled) return false;
            if (!changingSelection) SelectDefaultPin();
            return true;
        }
        if (entry == Enabled) session.Enabled = Enabled.Value;
        else if (entry == PinEnabled || entry == PinId) ApplyPin();
        else return entry == AlwaysShowLines || entry == ShowCloak || entry == GroundGuide ||
            entry == SprintGuide || entry == PogoGuide || entry == WallHeight || entry == StepHeight;
        return true;
    }

    private readonly TechniqueSettings[] techniques = new TechniqueSettings[Technique.All.Count];
    internal TechniqueSettings this[Technique key] => techniques[key.Index];

    internal ConfigEntry<bool> Enabled { get; }

    internal ConfigEntry<KeyboardShortcut> MenuShortcut { get; }

    internal ConfigEntry<bool> ShowGood { get; }
    internal ConfigEntry<bool> ShowObserved { get; }
    internal ConfigEntry<bool> ShowTiming { get; }
    internal ConfigEntry<bool> ShowFrames { get; }
    internal ConfigEntry<ToastPlacement> Placement { get; }
    internal ConfigEntry<bool> LastThree { get; }
    internal ConfigEntry<float> Duration { get; }

    internal ConfigEntry<string> PinId { get; }
    internal ConfigEntry<bool> PinEnabled { get; }
    internal ConfigEntry<StripPosition> PinPosition { get; }
    internal ConfigEntry<float> BackgroundOpacity { get; }
    internal ConfigEntry<KeyboardShortcut> TogglePin { get; }
    internal ConfigEntry<KeyboardShortcut> NextPin { get; }

    internal ConfigEntry<RulerSide> Side { get; }
    internal ConfigEntry<bool> AlwaysShowLines { get; }
    internal ConfigEntry<bool> ShowCloak { get; }
    internal ConfigEntry<bool> ShowHead { get; }
    internal ConfigEntry<bool> ShowPrevious { get; }
    internal ConfigEntry<bool> GroundGuide { get; }
    internal ConfigEntry<bool> SprintGuide { get; }
    internal ConfigEntry<bool> PogoGuide { get; }
    internal ConfigEntry<WallHeightMode> WallHeight { get; }
    internal ConfigEntry<StepJumpMode> StepHeight { get; }

    internal ConfigEntry<bool> SpeedEnabled { get; }
    internal ConfigEntry<SpeedometerPosition> SpeedPosition { get; }
    internal ConfigEntry<SpeedMeasurement> SpeedMode { get; }

    internal ConfigEntry<KeyboardShortcut> SpawnShortcut { get; }
    internal ConfigEntry<KeyboardShortcut> ClearShortcut { get; }
    internal ConfigEntry<DummyContactDamage> ContactDamage { get; }
    internal ConfigEntry<bool> TakeKnockback { get; }

    internal ConfigEntry<CrawMode> Craw { get; }

    internal ConfigEntry<bool> TintEnabled { get; }
    internal ConfigEntry<Color> TintColor { get; }

    internal Settings(ConfigFile file, PracticeSession session) {
        this.session = session;
        foreach (var entry in Technique.All) {
            foreach (var sequence in entry.Inputs) sequences.Add(sequence.Id, sequence);
            var item = new TechniqueSettings(file, entry);
            techniques[entry.Index] = item;
            owners.Add(item.Enabled, entry);
            if (item.MarginMs != null) owners.Add(item.MarginMs, entry);
            if (item.LandingMarginMs != null) owners.Add(item.LandingMarginMs, entry);
            Apply(entry);
        }

        Enabled = file.Bind("Tracking", "Enabled", true);

        MenuShortcut = file.Bind("Menu", "Open menu shortcut", new KeyboardShortcut(KeyCode.F8));

        ShowGood = file.Bind("Feedback", "Show good attempts", true);
        ShowObserved = file.Bind("Feedback", "Show ungraded observations", true);
        ShowTiming = file.Bind("Feedback", "Show timing details", true);
        ShowFrames = file.Bind("Feedback", "Include observed frames", false);
        Placement = file.Bind("Feedback", "Position", ToastPlacement.TopRight);
        LastThree = file.Bind("Feedback", "Last three", true);
        Duration = file.Bind("Feedback", "Display time in seconds", 3f,
            new ConfigDescription("Display time in seconds", new AcceptableValueRange<float>(1, 10)));

        PinId = file.Bind("Pinned inputs", "Sequence", "");
        PinEnabled = file.Bind("Pinned inputs", "Show inputs", false);
        PinPosition = file.Bind("Pinned inputs", "Position", StripPosition.TopCenter);
        BackgroundOpacity = file.Bind("Pinned inputs", "Background opacity", 0f,
            new ConfigDescription("Background opacity", new AcceptableValueRange<float>(0, 100)));
        TogglePin = file.Bind("Pinned inputs", "Toggle inputs", KeyboardShortcut.Empty);
        NextPin = file.Bind("Pinned inputs", "Next sequence", KeyboardShortcut.Empty);

        Side = file.Bind("Practice - Height", "Ruler side", RulerSide.Behind);
        AlwaysShowLines = file.Bind("Practice - Height", "Always show lines", false);
        ShowCloak = file.Bind("Practice - Height", "Cloak repress", true);
        ShowHead = file.Bind("Practice - Height", "Show head", true);
        ShowPrevious = file.Bind("Practice - Height", "Show previous", true);
        GroundGuide = file.Bind("Practice - Height", "Ground jumps", false);
        SprintGuide = file.Bind("Practice - Height", "Sprint jumps", false);
        PogoGuide = file.Bind("Practice - Height", "Neutral pogos", false);
        WallHeight = file.Bind("Practice - Height", "Walljump height", WallHeightMode.WithTiming);
        StepHeight = file.Bind("Practice - Height", "Stepjump gain", StepJumpMode.Off);

        SpeedEnabled = file.Bind("Speedometer", "Show speedometer", false);
        SpeedPosition = file.Bind("Speedometer", "Position", SpeedometerPosition.BottomRight);
        SpeedMode = file.Bind("Speedometer", "Measurement", SpeedMeasurement.Horizontal);

        SpawnShortcut = file.Bind("Practice - Dummy", "Spawn dummy shortcut", KeyboardShortcut.Empty);
        ClearShortcut = file.Bind("Practice - Dummy", "Clear dummies shortcut", KeyboardShortcut.Empty);
        ContactDamage = file.Bind("Practice - Dummy", "Contact damage", DummyContactDamage.EffectOnly);
        TakeKnockback = file.Bind("Practice - Dummy", "Dummy knockback", false);

        Craw = file.Bind("Practice - Craw", "Dive timing", CrawMode.Normal);

        TintEnabled = file.Bind("Practice - Visibility", "Tint unhittable enemies", false);
        TintColor = file.Bind("Practice - Visibility", "Unhittable tint color", new Color(.3f, .3f, 1f, .5f));

        session.Enabled = Enabled.Value;
        if (!sequences.ContainsKey(PinId.Value)) PinId.Value = "";
        ApplyPin();
    }
}
