using System;
using BepInEx.Configuration;
using SpeedrunGym.Configuration;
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
        input = Margin("Input margin", value => current.MarginMs!.Value = value);
        landing = Margin("Landing margin", value => current.LandingMarginMs!.Value = value);
        controls.Symbol(root, "Restore default margins", Motif.Reset, Reset, out _, plain: true).Size(46, 44);

        NumberField Margin(string label, Action<float> store) =>
            new(fields, controls, label, range.MinValue, range.MaxValue, " ms", value => {
                store(value);
                changed();
            }, compact: true, snapToTenths: true);
    }

    internal void Bind(TechniqueSettings settings) {
        current = settings;
        BindField(input, settings.MarginMs);
        BindField(landing, settings.LandingMarginMs);
        root.SetVisible(settings.MarginMs != null || settings.LandingMarginMs != null);
    }

    private static void BindField(NumberField field, ConfigEntry<float>? setting) {
        field.Root.SetVisible(setting != null);
        // Older or hand-edited values can be more precise than the slider.
        if (setting != null) field.Show(setting.Value, GameTime.Margin(setting.Value)?.TotalMilliseconds.ToString("0.####"));
    }

    private void Reset() {
        if (current.MarginMs is { } first) first.Value = (float)first.DefaultValue;
        if (current.LandingMarginMs is { } second) second.Value = (float)second.DefaultValue;
        Bind(current);
        changed();
    }
}
