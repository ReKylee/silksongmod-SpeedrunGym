using System;
using System.Collections.Generic;
using SpeedrunGym.Game.Input;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.UI.Widgets;

namespace SpeedrunGym.UI.Journal;

internal sealed class JournalControls(JournalArt art, PlayerInputReader inputs) {
	private readonly List<Image> handles = [];
	private readonly List<Text> headings = [];
	private readonly List<Image> pointers = [];
	internal JournalArt Art => art;
	internal PlayerInputReader Inputs => inputs;

	internal void Refresh() {
		art.Refresh();
		foreach (Text label in headings) label.font = art.Heading;
		foreach (Image pointer in pointers) {
			pointer.sprite = art.Selector;
			pointer.rectTransform.sizeDelta = Vector2.one * (pointer.sprite == art[Motif.Star] ? 20 : 44);
		}

		foreach (Image handle in handles) handle.sprite = art.Thumb;
	}

	internal Text Heading(RectTransform parent,
						  string text,
						  int size = 24,
						  TextAnchor align = TextAnchor.MiddleCenter) {
		Text heading = Box(parent, "Heading").Label(art.Heading, text, size, Ivory, align);
		headings.Add(heading);
		return heading;
	}

	internal RectTransform Section(RectTransform parent, string name, string? note = null) {
		RectTransform body = Column(parent, name, 10, 20);
		body.Frame(art[Motif.Panel]);
		Heading(body, name, 24, TextAnchor.MiddleLeft).Size(height: 36);
		if (note != null) art.Text(body, note, 17, Silver);
		return body;
	}

	internal static void Style(Selectable control, Graphic target) {
		control.targetGraphic = target;
		control.colors = new ColorBlock {
			normalColor = new Color(.84f, .87f, .95f, .93f),
			pressedColor = Gold,
			highlightedColor = Color.white,
			selectedColor = new Color(1, .94f, .80f),
			disabledColor = Color.gray,
			colorMultiplier = 1f, fadeDuration = .08f
		};
	}

	internal Button ActionButton(RectTransform parent, string title, Action click, out Text label, bool plain = false) {
		RectTransform face = Box(parent, title);
		label = art.Text(face, title, 18, Ivory, TextAnchor.MiddleCenter);
		label.rectTransform.Fill(8, 0, 8);
		label.resizeTextForBestFit = true;
		label.resizeTextMinSize = 14;
		label.resizeTextMaxSize = 18;
		return MakeButton(face, label, click, plain);
	}

	internal Button Symbol(RectTransform parent,
						   string title,
						   Motif symbol,
						   Action click,
						   out Image icon,
						   bool plain = false) {
		RectTransform face = Box(parent, title);
		icon = Box(face, title).Paint(art[symbol], Ivory);
		icon.rectTransform.At(Center, 0, 0, 26, 26);
		return MakeButton(face, icon, click, plain);
	}

	internal Button MakeButton(RectTransform face, Graphic content, Action click, bool plain) {
		Button button = face.gameObject.AddComponent<Button>();
		if (plain) {
			face.Paint(null, Color.clear, true);
			Style(button, content);
		}
		else {
			Style(button, face.Frame(art[Motif.Button], true));
		}

		button.onClick.AddListener(click.Invoke);
		return button;
	}

	internal Slider Slider(RectTransform parent, float min, float max, Action<float> commit) {
		RectTransform bar = Box(parent, "Value");
		bar.Size(height: 40, grow: 1);
		bar.Paint(null, Color.clear, true);
		Slider slider = bar.gameObject.AddComponent<Slider>();
		RectTransform rail = Box(bar, "Track");
		rail.anchorMin = Left;
		rail.anchorMax = Right;
		rail.offsetMin = new Vector2(14, -2);
		rail.offsetMax = new Vector2(-14, 2);
		rail.Paint(null, new Color(.55f, .65f, .70f, .38f));
		RectTransform filling = Box(rail, "Fill");
		filling.Fill();
		filling.Paint(null, Gold);
		Image knob = Box(rail, "Handle").Paint(art.Thumb, Color.white);
		knob.rectTransform.sizeDelta = Vector2.one * 30;
		handles.Add(knob);
		slider.minValue = min;
		slider.maxValue = max;
		slider.handleRect = knob.rectTransform;
		slider.fillRect = filling;
		Style(slider, knob);
		slider.onValueChanged.AddListener(commit.Invoke);
		return slider;
	}

	internal TabButton Tab(RectTransform parent, string name, Action click, int size = 22) {
		RectTransform root = Box(parent, name);
		Text caption = Heading(root, name, size);
		caption.rectTransform.Fill(25, 0, 25);
		caption.resizeTextForBestFit = true;
		caption.resizeTextMaxSize = size;
		caption.resizeTextMinSize = 14;
		caption.horizontalOverflow = HorizontalWrapMode.Wrap;
		RectTransform marks = Box(root, "Selection");
		marks.Fill();
		foreach (bool right in new[] { false, true }) {
			Image cursor = Box(marks, "Cursor").Paint(art.Selector, Gold);
			cursor.rectTransform.At(right ? Right : Left, 0, 0, 40, 40);
			cursor.rectTransform.pivot = Center;
			cursor.rectTransform.anchoredPosition = new Vector2(right ? -13 : 13, 0);
			if (right) cursor.rectTransform.localScale = new Vector3(-1, 1, 1);
			pointers.Add(cursor);
		}

		TabButton result = new(MakeButton(root, caption, click, true), marks);
		result.Select(false);
		return result;
	}
}

internal sealed class TabButton(Button button, RectTransform cursors) {
	internal Button Button => button;

	internal void Select(bool active) {
		cursors.SetVisible(active);
		ColorBlock colors = button.colors;
		colors.normalColor = active ? Gold : Silver;
		colors.selectedColor = active ? Gold : Ivory;
		button.colors = colors;
	}
}

internal sealed class ScrollPane {
	internal readonly RectTransform Content;
	internal readonly ScrollRect Scroll;

	internal ScrollPane(RectTransform parent, string name, int gap = 10, int inset = 0) {
		RectTransform pane = Box(parent, name);
		RectTransform viewport = Box(pane, "Viewport");
		viewport.Fill(right: 16);
		viewport.Paint(null, Color.clear, true);
		viewport.gameObject.AddComponent<RectMask2D>();
		Content = Column(viewport, "Content", gap, inset);
		Content.TopRow(0, 0);
		Content.pivot = Top;
		Content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

		Scroll = pane.gameObject.AddComponent<ScrollRect>();
		Scroll.viewport = viewport;
		Scroll.content = Content;
		Scroll.horizontal = Scroll.inertia = false;
		Scroll.scrollSensitivity = 46;
		Scroll.movementType = ScrollRect.MovementType.Clamped;
		RectTransform strip = Box(pane, "Scroll bar");
		strip.anchorMin = Vector2.right;
		strip.anchorMax = Vector2.one;
		strip.offsetMin = new Vector2(-14, 0);
		strip.offsetMax = Vector2.zero;
		strip.Paint(null, Color.clear, true);
		RectTransform grip = Box(strip, "Handle");
		grip.Fill();
		RectTransform thumb = Box(grip, "Indicator");
		thumb.Fill(5, 0, 5);
		Scrollbar bar = strip.gameObject.AddComponent<Scrollbar>();
		bar.navigation = new Navigation { mode = Navigation.Mode.None };
		bar.direction = Scrollbar.Direction.BottomToTop;
		bar.targetGraphic = thumb.Paint(null, Gold, true);
		bar.handleRect = grip;
		Scroll.verticalScrollbar = bar;
		Scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
	}

	internal RectTransform Root => (RectTransform)Scroll.transform;

	internal void Restore(float position) {
		Scroll.StopMovement();
		LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
		Scroll.verticalNormalizedPosition = position;
	}

	internal static void Reveal(GameObject selected) {
		ScrollRect? pane = selected.GetComponentInParent<ScrollRect>();
		if (!pane || !selected.transform.IsChildOf(pane.content)) return;
		RectTransform rect = (RectTransform)selected.transform;
		float top = pane.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.max)).y;
		float bottom = pane.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).y;
		Rect bounds = pane.viewport.rect;
		float dy = top > bounds.yMax ? bounds.yMax - top : bottom < bounds.yMin ? bounds.yMin - bottom : 0;
		if (dy != 0) pane.content.anchoredPosition += new Vector2(0, dy);
	}
}
