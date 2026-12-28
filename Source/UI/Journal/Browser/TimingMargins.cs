using System;
using BepInEx.Configuration;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using UnityEngine;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Displays only the margins declared by the selected technique. Reset reads each default
/// from its config entry, so the journal never needs its own set of timing targets.
/// </summary>
internal sealed class TimingMargins {
    private readonly RectTransform root;
    private readonly NumberField input, landing;
    private readonly Action changed;
    private TechniqueSettings current = null!;

    internal TimingMargins(RectTransform parent, JournalControls controls, Action changed) {
        this.changed = changed;
        root = Row(parent, "Margins", 18);
        root.GetComponent<UnityEngine.UI.HorizontalLayoutGroup>().padding = new UnityEngine.RectOffset(84, 84, 4, 4);
        var fields = Column(root, "Timing", 4);
        fields.Size(0, grow: 1);
        var range = TechniqueSettings.MarginRange;
        input = new NumberField(fields, controls, "Input margin", range.MinValue, range.MaxValue, " ms", value => {
            current.MarginMs!.Value = value;
            changed();
        }, compact: true);
        landing = new NumberField(fields, controls, "Landing margin", range.MinValue, range.MaxValue, " ms", value => {
            current.LandingMarginMs!.Value = value;
            changed();
        }, compact: true);
        controls.Symbol(root, "Restore default margins", Motif.Reset, Reset, out _, plain: true).Size(46, 44);
    }

    internal void Bind(TechniqueSettings settings) {
        current = settings;
        BindField(input, settings.MarginMs);
        BindField(landing, settings.LandingMarginMs);
        root.SetVisible(settings.MarginMs != null || settings.LandingMarginMs != null);
    }

    private static void BindField(NumberField field, ConfigEntry<float>? setting) {
        field.Root.SetVisible(setting != null);
        if (setting != null) field.Show(setting.Value);
    }

    private void Reset() {
        if (current.MarginMs is { } first) first.Value = (float)first.DefaultValue;
        if (current.LandingMarginMs is { } second) second.Value = (float)second.DefaultValue;
        Bind(current);
        changed();
    }
}
