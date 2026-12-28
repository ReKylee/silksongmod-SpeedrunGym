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
    private readonly Slider slider;
    private readonly Text value;
    private readonly string unit;
    internal readonly RectTransform Root;

    internal NumberField(RectTransform parent, JournalControls controls, string label, float min, float max,
        string unit, Action<float> edit, bool compact = false) {
        this.unit = unit;
        Root = Row(parent, label, compact ? 8 : 12);
        controls.Art.Text(Root, label).Size(compact ? 152 : 180, compact ? 40 : 42);
        slider = controls.Slider(Root, min, max, amount => {
            edit(amount);
            Show(amount);
        });
        value = controls.Art.Text(Root, "", 17, Gold, TextAnchor.MiddleRight);
        value.Size(compact ? 86 : 74, compact ? 40 : 42);
    }

    internal void Show(float amount) {
        slider.SetValueWithoutNotify(amount);
        value.text = $"{amount:0.#}{unit}";
    }
}
