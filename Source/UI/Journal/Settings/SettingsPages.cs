using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Text = UnityEngine.UI.Text;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Connects journal controls to their config entries. Refresh runs on page changes and
/// edits so values changed through shortcuts are visible when the journal reopens.
/// </summary>
internal sealed partial class SettingsPages(JournalControls controls, Settings settings,
    OptionPicker picker, ShortcutEditor shortcuts) {
    private readonly List<Action> refresh = [];
    private JournalArt Art => controls.Art;

    internal void Refresh() {
        foreach (var update in refresh) update();
    }

    private static void Columns(RectTransform parent, out RectTransform left, out RectTransform right) {
        var row = Row(parent, "Columns", 18, alignment: TextAnchor.UpperLeft);
        left = Column(row, "Left", 16);
        right = Column(row, "Right", 16);
        left.Size(0, grow: 1);
        right.Size(0, grow: 1);
    }

    private Button Command(RectTransform parent, string name, Action click) {
        var button = controls.ActionButton(parent, name, click, out _);
        button.Size(0, 46, 1);
        return button;
    }

    private RectTransform Field(RectTransform parent, string name) {
        var row = Row(parent, name, 12);
        Art.Text(row, name).Size(0, 42, 1);
        return row;
    }

    private void Toggle(RectTransform parent, string label, ConfigEntry<bool> setting) {
        var button = controls.Symbol(Field(parent, label), label, Motif.Empty, () => {
            setting.Value = !setting.Value;
            Refresh();
        }, out var tick, true);
        button.Size(46, 42);
        refresh.Add(() => {
            tick.sprite = Art[setting.Value ? Motif.Checked : Motif.Empty];
            tick.color = setting.Value ? Jade : Silver;
        });
    }

    private RectTransform Choice<T>(RectTransform parent, string name, ConfigEntry<T> setting,
        params Option<T>[] options) {
        var row = Field(parent, name);
        var choice = controls.ActionButton(row, name, Show, out var caption);
        choice.Size(235, 44);
        caption.rectTransform.Fill(14, 0, 36);
        caption.alignment = TextAnchor.MiddleLeft;
        Box((RectTransform)choice.transform, "Open").Paint(Art[Motif.Expand], Gold)
            .rectTransform.At(Right, -12, 0, 20, 20);
        refresh.Add(() => {
            foreach (var item in options) {
                if (!EqualityComparer<T>.Default.Equals(setting.Value, item.Value)) continue;
                caption.text = item.Label;
                break;
            }
        });
        return row;

        void Show() => picker.Show(name, options, setting.Value, value => {
            setting.Value = value;
            Refresh();
        });
    }

    private void Adjust(RectTransform parent, string label, ConfigEntry<float> setting, string unit) {
        var range = (AcceptableValueRange<float>)setting.Description.AcceptableValues;
        var field = new NumberField(parent, controls, label, range.MinValue, range.MaxValue, unit,
            amount => setting.Value = amount);
        refresh.Add(() => field.Show(setting.Value));
    }

    internal void Bindings(RectTransform parent) {
        var menu = controls.Section(parent, "Journal", "Press F8 by default or use the pause menu.");
        Shortcut(menu, "Open Speedrun Gym Plus", settings.MenuShortcut);
        var pins = controls.Section(parent, "Pinned inputs", "Cycle through enabled techniques and their variations.");
        Shortcut(pins, "Toggle inputs", settings.TogglePin);
        Shortcut(pins, "Next sequence", settings.NextPin);
        var tools = controls.Section(parent, "Practice actions");
        Shortcut(tools, "Spawn training dummy", settings.SpawnShortcut);
        Shortcut(tools, "Remove all dummies", settings.ClearShortcut);
    }

    private void Shortcut(RectTransform parent, string name, ConfigEntry<KeyboardShortcut> entry) {
        var row = Field(parent, name);
        Text caption = null!;
        var button = controls.ActionButton(row, "Bind", () => shortcuts.Edit(entry, caption), out caption);
        button.Size(300, 46);
        controls.Symbol(row, "Clear", Motif.Close, () => {
            shortcuts.Cancel();
            entry.Value = KeyboardShortcut.Empty;
            UpdateLabel();
        }, out _).Size(46, 46);
        refresh.Add(UpdateLabel);

        void UpdateLabel() => caption.text = ShortcutEditor.Describe(entry.Value);
    }
}
