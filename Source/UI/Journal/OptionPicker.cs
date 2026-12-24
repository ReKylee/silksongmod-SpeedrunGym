using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static SpeedrunGym.UI.Widgets;

namespace SpeedrunGym.UI.Journal;

internal sealed class OptionPicker {
	private readonly List<(Button Button, Text Label)> choices = [];
	private readonly JournalControls controls;
	private readonly RectTransform overlay;
	private readonly Text title;
	private Action<int>? commit;
	private GameObject? previous;

	internal OptionPicker(RectTransform parent, JournalControls controls) {
		this.controls = controls;
		overlay = Box(parent, "Options");
		overlay.Fill();
		Image shade = overlay.Paint(null, new Color(0, 0, 0, .58f), true);
		Button dismiss = overlay.gameObject.AddComponent<Button>();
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

	internal bool Open => overlay.gameObject.activeSelf;
	internal RectTransform Root { get; }

	internal void Show<T>(string heading, ConfigEntry<T> setting, (string Label, T Value)[] options, Action changed) {
		previous = EventSystem.current.currentSelectedGameObject;
		title.text = heading;
		while (choices.Count < options.Length) {
			int item = choices.Count;
			Button action = controls.ActionButton(Root, "Select", () => commit?.Invoke(item), out Text label);
			action.Size(height: 48);
			choices.Add((action, label));
		}

		int selected = 0;
		for (int i = 0; i < choices.Count; ++i) {
			(Button button, Text label) = choices[i];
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
