using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using SpeedrunGym.Configuration;
using SpeedrunGym.Display;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Text = UnityEngine.UI.Text;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Connects journal controls to their config entries. Refresh runs on page changes and
/// edits so values changed through shortcuts are visible when the journal reopens.
/// </summary>
internal sealed partial class SettingsPages(JournalControls controls, Settings settings, ShortcutEditor shortcuts) {
    private readonly record struct Option<T>(string Label, T Value);
    private readonly List<Action> refresh = [];
    private JournalArt Art => controls.Art;

    internal void Refresh() {
        foreach (var update in refresh) update();
    }

    private static void Columns(RectTransform parent, out RectTransform left, out RectTransform right) {
        var row = Row(parent, "Columns", 108, alignment: TextAnchor.UpperCenter);
        left = Column(row, "Left", 26);
        right = Column(row, "Right", 26);
        // Keep the columns centered on wide screens and let them shrink equally at 4:3.
        left.Size(0).preferredWidth = right.Size(0).preferredWidth = 730;
    }

    private Button Command(RectTransform parent, string name, Action click) {
        var button = controls.ActionButton(parent, name, click, out var label, plain: true);
        label.color = Gold;
        label.resizeTextForBestFit = false;
        label.fontSize = 23;
        label.alignment = TextAnchor.MiddleLeft;
        label.rectTransform.Fill();
        button.Size(Mathf.Ceil(label.preferredWidth) + 8, 42);
        return button;
    }

    private RectTransform Field(RectTransform parent, string name) {
        var row = Row(parent, name, 12);
        var label = Art.Text(row, name, 23);
        label.Size(0, 42, 1);
        label.Fit(18, 23);
        return row;
    }

    private void Toggle(RectTransform parent, string label, ConfigEntry<bool> setting) {
        var button = controls.Symbol(Field(parent, label), label, Motif.Empty, () => {
            setting.Value = !setting.Value;
            Refresh();
        }, out var tick, true);
        button.Size(NumberField.ValueWidth, 42);
        tick.rectTransform.sizeDelta = Vector2.one * 32;
        refresh.Add(() => {
            tick.sprite = Art[setting.Value ? Motif.Checked : Motif.Empty];
            tick.color = setting.Value ? Jade : Silver;
        });
    }

    private RectTransform Choice<T>(RectTransform parent, string name, ConfigEntry<T> setting,
        params Option<T>[] options) {
        var row = Field(parent, name);
        var face = Box(row, "Choice");
        face.Size(NumberField.ValueWidth, 42);
        var choice = face.gameObject.AddComponent<OptionField>();
        face.Paint(null, Color.clear, true);
        var caption = Art.Text(face, "", 22, Ivory, TextAnchor.MiddleCenter);
        caption.rectTransform.Fill(38, 0, 38);
        caption.Fit(18, 22);
        JournalControls.Style(choice, caption);
        var previous = Box(face, "Previous").Paint(Art[Motif.Next], Gold).rectTransform;
        previous.At(Left, 34, 0, 32, 32);
        previous.localScale = new Vector3(-1, 1, 1);
        Box(face, "Next").Paint(Art[Motif.Next], Gold).rectTransform.At(Right, -2, 0, 32, 32);

        choice.Change = direction => {
            int next = (SelectedIndex() + direction + options.Length) % options.Length;
            setting.Value = options[next].Value;
            Refresh();
        };
        refresh.Add(() => caption.text = options[SelectedIndex()].Label);
        return row;

        int SelectedIndex() {
            for (int i = 0; i < options.Length; i++)
                if (EqualityComparer<T>.Default.Equals(setting.Value, options[i].Value)) return i;
            return 0;
        }
    }

    private void Adjust(RectTransform parent, string label, ConfigEntry<float> setting, string unit) {
        var range = (AcceptableValueRange<float>)setting.Description.AcceptableValues;
        var field = new NumberField(parent, controls, label, range.MinValue, range.MaxValue, unit,
            amount => setting.Value = amount);
        refresh.Add(() => field.Show(setting.Value));
    }

    internal void Bindings(RectTransform parent) {
        var page = Column(Row(parent, "Shortcuts"), "Bindings", 34);
        page.Size(996);
        var menu = controls.Section(page, "Journal", "Choose a shortcut and press the new keys. Esc cancels the change.");
        Shortcut(menu, "Open Speedrun Gym Plus", settings.MenuShortcut);
        var pins = controls.Section(page, "Pinned inputs");
        Shortcut(pins, "Toggle inputs", settings.TogglePin);
        Shortcut(pins, "Next sequence", settings.NextPin);
        var tools = controls.Section(page, "Training dummy");
        Shortcut(tools, "Spawn training dummy", settings.SpawnShortcut);
        Shortcut(tools, "Remove all dummies", settings.ClearShortcut);
    }

    private void Shortcut(RectTransform parent, string name, ConfigEntry<KeyboardShortcut> entry) {
        var row = Field(parent, name);
        Text caption = null!;
        var button = controls.ActionButton(row, "Bind", () => shortcuts.Edit(entry, caption), out caption, plain: true);
        caption.color = Gold;
        caption.Fit(16, 23);
        button.Size(280, 46);
        controls.Symbol(row, "Clear", Motif.Close, () => {
            shortcuts.Cancel();
            entry.Value = KeyboardShortcut.Empty;
            UpdateLabel();
            button.Select();
        }, out var clear, plain: true).Size(46, 46);
        clear.color = Silver;
        refresh.Add(UpdateLabel);

        void UpdateLabel() => caption.text = ShortcutEditor.Describe(entry.Value);
    }
}
