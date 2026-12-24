using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SpeedrunGym.Display;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class OptionPicker {
    private readonly JournalControls controls;
    private readonly RectTransform overlay;
    private readonly RectTransform panel;
    private readonly Text title;
    private readonly List<(Button Button, Text Label)> choices = [];
    private Action<int>? commit;
    private GameObject? previous;
    internal bool Open => overlay.gameObject.activeSelf;
    internal RectTransform Root => panel;

    internal OptionPicker(RectTransform parent, JournalControls controls) {
        this.controls = controls;
        overlay = Box(parent, "Options");
        overlay.Fill();
        var shade = overlay.Paint(null, new Color(0, 0, 0, .58f), true);
        var dismiss = overlay.gameObject.AddComponent<Button>();
        dismiss.navigation = new Navigation { mode = Navigation.Mode.None };
        dismiss.targetGraphic = shade;
        dismiss.transition = Selectable.Transition.None;
        dismiss.onClick.AddListener(Close);
        panel = Column(overlay, "Choices", 6, 20);
        panel.Frame(controls.Art[Motif.Window], true);
        panel.At(Center, 0, 0, 460, 0);
        panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        title = controls.Heading(panel, "");
        title.Size(height: 44);
        overlay.SetVisible(false);
    }

    internal void Show<T>(string heading, ConfigEntry<T> setting, (string Label, T Value)[] options, Action changed) {
        previous = EventSystem.current.currentSelectedGameObject;
        title.text = heading;
        while (choices.Count < options.Length) {
            int item = choices.Count;
            var action = controls.ActionButton(panel, "Select", () => commit?.Invoke(item), out var label);
            action.Size(height: 48);
            choices.Add((action, label));
        }
        int selected = 0;
        for (int i = 0; i < choices.Count; ++i) {
            var (button, label) = choices[i];
            button.SetVisible(i < options.Length);
            if (i >= options.Length) continue;
            button.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = choices[(i + options.Length - 1) % options.Length].Button,
                selectOnDown = choices[(i + 1) % options.Length].Button
            };
            bool active = EqualityComparer<T>.Default.Equals(setting.Value, options[i].Value);
            if (active) selected = i;
            label.text = options[i].Label;
            label.color = active ? Jade : Ivory;
        }
        commit = index => {
            setting.Value = options[index].Value;
            changed();
            Close();
        };
        overlay.SetVisible(true);
        overlay.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        choices[selected].Button.Select();
    }

    internal void Close() {
        if (!Open) return;
        commit = null;
        overlay.SetVisible(false);
        if (previous && previous!.activeInHierarchy && EventSystem.current)
            EventSystem.current.SetSelectedGameObject(previous);
        previous = null;
    }
}
