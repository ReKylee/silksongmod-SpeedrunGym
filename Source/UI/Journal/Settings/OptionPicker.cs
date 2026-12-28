using System;
using System.Collections.Generic;
using SpeedrunGym.Display;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal readonly record struct Option<T>(string Label, T Value);

/// <summary>
/// One popup serves every settings page. Focus stays inside the choices until the player
/// selects a value or dismisses the popup.
/// </summary>
internal sealed class OptionPicker {
    private sealed record Choice(Button Button, Text Label);

    private readonly JournalControls controls;
    private readonly RectTransform overlay;
    private readonly Text title;
    private readonly List<Choice> choices = [];
    private Action<int>? commit;
    private GameObject? previous;
    internal bool Open => overlay.gameObject.activeSelf;
    internal RectTransform Root { get; }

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
        Root = Column(overlay, "Choices", 6, 20);
        Root.Frame(controls.Art[Motif.Window], true);
        Root.At(Center, 0, 0, 460, 0);
        Root.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        title = controls.Heading(Root, "");
        title.Size(height: 44);
        overlay.SetVisible(false);
    }

    internal void Show<T>(string heading, Option<T>[] options, T current, Action<T> select) {
        previous = EventSystem.current.currentSelectedGameObject;
        title.text = heading;
        while (choices.Count < options.Length) {
            int index = choices.Count;
            var button = controls.ActionButton(Root, "Select", () => commit?.Invoke(index), out var label);
            button.Size(height: 48);
            choices.Add(new Choice(button, label));
        }
        int selected = 0;
        for (int i = 0; i < choices.Count; i++) {
            var choice = choices[i];
            choice.Button.SetVisible(i < options.Length);
            if (i >= options.Length) continue;
            choice.Button.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = choices[(i + options.Length - 1) % options.Length].Button,
                selectOnDown = choices[(i + 1) % options.Length].Button
            };
            bool active = EqualityComparer<T>.Default.Equals(current, options[i].Value);
            if (active) selected = i;
            choice.Label.text = options[i].Label;
            choice.Label.color = active ? Jade : Ivory;
        }
        commit = index => {
            select(options[index].Value);
            Close();
        };
        overlay.SetVisible(true);
        overlay.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(Root);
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
