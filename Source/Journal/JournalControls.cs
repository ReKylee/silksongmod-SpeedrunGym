using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Display;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class JournalControls(JournalArt art) {
    private readonly List<Text> headings = [];
    private readonly List<Image> pointers = [];
    private readonly List<Image> handles = [];
    internal JournalArt Art => art;

    internal void Refresh() {
        art.Refresh();
        foreach (var label in headings) label.font = art.Heading;
        foreach (var pointer in pointers) {
            pointer.sprite = art.Selector;
            pointer.rectTransform.sizeDelta = Vector2.one * (pointer.sprite == art[Motif.Star] ? 20 : 44);
        }
        foreach (var handle in handles) handle.sprite = art.Thumb;
    }

    internal Text Heading(RectTransform parent, string text, int size = 24, TextAnchor align = TextAnchor.MiddleCenter) {
        var heading = Box(parent, "Heading").Label(art.Heading, text, size, Ivory, align);
        headings.Add(heading);
        return heading;
    }

    internal RectTransform Section(RectTransform parent, string name, string? note = null) {
        var body = Column(parent, name, 10, 20);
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
        var face = Box(parent, title);
        var button = face.gameObject.AddComponent<Button>();
        label = art.Text(face, title, 18, Ivory, TextAnchor.MiddleCenter);
        label.rectTransform.Fill(8, 0, 8);
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = 18;
        if (plain) {
            face.Paint(null, Color.clear, true);
            Style(button, label);
        } else Style(button, face.Frame(art[Motif.Button], true));
        button.onClick.AddListener(click.Invoke);
        return button;
    }

    internal Button Symbol(RectTransform parent, string title, Motif symbol, Action click, out Image icon,
        bool plain = false) {
        var face = Box(parent, title);
        var button = face.gameObject.AddComponent<Button>();
        icon = Box(face, title).Paint(art[symbol], Ivory);
        icon.rectTransform.At(Center, 0, 0, 26, 26);
        if (plain) {
            face.Paint(null, Color.clear, true);
            Style(button, icon);
        } else Style(button, face.Frame(art[Motif.Button], true));
        button.onClick.AddListener(click.Invoke);
        return button;
    }

    internal Slider Slider(RectTransform parent, float min, float max, Action<float> commit) {
        var bar = Box(parent, "Value");
        bar.Size(height: 40, grow: 1);
        bar.Paint(null, Color.clear, true);
        var slider = bar.gameObject.AddComponent<Slider>();
        var rail = Box(bar, "Track");
        rail.anchorMin = Left;
        rail.anchorMax = Right;
        rail.offsetMin = new Vector2(14, -2);
        rail.offsetMax = new Vector2(-14, 2);
        rail.Paint(null, new Color(.55f, .65f, .70f, .38f));
        var filling = Box(rail, "Fill");
        filling.Fill();
        filling.Paint(null, Gold);
        var knob = Box(rail, "Handle").Paint(art.Thumb, Color.white);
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
        var root = Box(parent, name);
        var button = root.gameObject.AddComponent<Button>();
        root.Paint(null, Color.clear, true);
        var caption = Heading(root, name, size);
        caption.rectTransform.Fill(25, 0, 25);
        caption.resizeTextForBestFit = true;
        caption.resizeTextMaxSize = size;
        caption.resizeTextMinSize = 14;
        caption.horizontalOverflow = HorizontalWrapMode.Wrap;
        var marks = Box(root, "Selection");
        marks.Fill();
        foreach (bool right in new[] { false, true }) {
            var cursor = Box(marks, "Cursor").Paint(art.Selector, Gold);
            cursor.rectTransform.At(right ? Right : Left, 0, 0, 40, 40);
            cursor.rectTransform.pivot = Center;
            cursor.rectTransform.anchoredPosition = new Vector2(right ? -13 : 13, 0);
            if (right) cursor.rectTransform.localScale = new Vector3(-1, 1, 1);
            pointers.Add(cursor);
        }
        Style(button, caption);
        button.onClick.AddListener(click.Invoke);
        var result = new TabButton(button, marks);
        result.Select(false);
        return result;
    }
}

internal sealed class TabButton(Button button, RectTransform cursors) {
    internal Button Button => button;

    internal void Select(bool active) {
        cursors.SetVisible(active);
        var colors = button.colors;
        colors.normalColor = active ? Gold : Silver;
        colors.selectedColor = active ? Gold : Ivory;
        button.colors = colors;
    }
}

internal sealed class ScrollPane {
    internal readonly ScrollRect Scroll;
    internal RectTransform Root => (RectTransform)Scroll.transform;
    internal readonly RectTransform Content;

    internal ScrollPane(RectTransform parent, string name, int gap = 10, int inset = 0) {
        var pane = Box(parent, name);
        var viewport = Box(pane, "Viewport");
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
        var strip = Box(pane, "Scroll bar");
        strip.anchorMin = Vector2.right;
        strip.anchorMax = Vector2.one;
        strip.offsetMin = new Vector2(-14, 0);
        strip.offsetMax = Vector2.zero;
        strip.Paint(null, Color.clear, true);
        var grip = Box(strip, "Handle");
        grip.Fill();
        var thumb = Box(grip, "Indicator");
        thumb.Fill(5, 0, 5);
        var bar = strip.gameObject.AddComponent<Scrollbar>();
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.targetGraphic = thumb.Paint(null, Gold, true);
        bar.handleRect = grip;
        Scroll.verticalScrollbar = bar;
        Scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    internal void Restore(float position) {
        Scroll.StopMovement();
        LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
        Scroll.verticalNormalizedPosition = position;
    }

    internal static void Reveal(GameObject selected) {
        var pane = selected.GetComponentInParent<ScrollRect>();
        if (!pane || !selected.transform.IsChildOf(pane.content)) return;
        var rect = (RectTransform)selected.transform;
        var top = pane.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.max)).y;
        var bottom = pane.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).y;
        var bounds = pane.viewport.rect;
        float dy = top > bounds.yMax ? bounds.yMax - top : bottom < bounds.yMin ? bounds.yMin - bottom : 0;
        if (dy != 0) pane.content.anchoredPosition += new Vector2(0, dy);
    }
}
