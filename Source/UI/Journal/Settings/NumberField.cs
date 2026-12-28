using System;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// A slider and its formatted value. Restoring a setting with <see cref="Show"/>
/// leaves the stored value and the edit callback untouched.
/// </summary>
internal sealed class NumberField {
    // Keep the slider close to the center of the other settings so vertical
    // controller navigation lands on it instead of skipping to the next row.
    internal const int ValueWidth = 280;
    private readonly Slider slider;
    private readonly Text value;
    private readonly string unit;
    internal readonly RectTransform Root;

    internal NumberField(RectTransform parent, JournalControls controls, string label, float min, float max,
        string unit, Action<float> edit, bool compact = false, bool snapToTenths = false) {
        this.unit = unit;
        Root = Row(parent, label, compact ? 8 : 12);
        var name = controls.Art.Text(Root, label, compact ? 21 : 23);
        var field = Root;
        if (compact) name.Size(178, 40);
        else {
            name.Size(0, 42, 1);
            field = Row(Root, "Amount", 4);
            field.Size(ValueWidth);
        }
        slider = controls.Slider(field, min, max, amount => {
            if (snapToTenths) amount = MathF.Round(amount, 1);
            edit(amount);
            Show(amount);
        });
        value = controls.Art.Text(field, "", 21, Gold, TextAnchor.MiddleRight);
        value.Size(compact ? 86 : 62, compact ? 40 : 42);
        if (compact) value.Fit(13, 21);
    }

    internal void Show(float amount, string? formatted = null) {
        slider.SetValueWithoutNotify(amount);
        value.text = (formatted ?? amount.ToString("0.#")) + unit;
    }
}
