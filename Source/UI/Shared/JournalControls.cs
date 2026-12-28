using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Display;
using Button = UnityEngine.UI.Button;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Keeps the journal's headings and controls in sync with the current game menu.
/// </summary>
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
        label = art.Text(face, title, 18, Ivory, TextAnchor.MiddleCenter);
        label.rectTransform.Fill(8, 0, 8);
        label.Fit(14, 18);
        return MakeButton(face, label, click, plain);
    }

    internal Button Symbol(RectTransform parent, string title, Motif symbol, Action click, out Image icon,
        bool plain = false) {
        var face = Box(parent, title);
        icon = Box(face, title).Paint(art[symbol], Ivory);
        icon.rectTransform.At(Center, 0, 0, 26, 26);
        return MakeButton(face, icon, click, plain);
    }

    private Button MakeButton(RectTransform face, Graphic content, Action click, bool plain) {
        var button = face.gameObject.AddComponent<Button>();
        if (plain) face.Paint(null, Color.clear, true);
        Style(button, plain ? content : face.Frame(art[Motif.Button], true));
        button.onClick.AddListener(click.Invoke);
        return button;
    }

    internal Slider Slider(RectTransform parent, float min, float max, Action<float> commit) {
        var bar = Box(parent, "Value");
        bar.Size(height: 40, grow: 1);
        var slider = bar.gameObject.AddComponent<Slider>();
        bar.Paint(null, Color.clear, true);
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
        var caption = Heading(root, name, size);
        caption.rectTransform.Fill(25, 0, 25);
        caption.Fit(14, size);
        var marks = Box(root, "Selection");
        marks.Fill();
        AddCursor(marks, right: false);
        AddCursor(marks, right: true);
        var result = new TabButton(MakeButton(root, caption, click, plain: true), marks);
        result.Select(false);
        return result;
    }

    private void AddCursor(RectTransform marks, bool right) {
        var cursor = Box(marks, "Cursor").Paint(art.Selector, Gold);
        cursor.rectTransform.At(right ? Right : Left, right ? -13 : 13, 0, 40, 40);
        cursor.rectTransform.pivot = Center;
        if (right) cursor.rectTransform.localScale = new Vector3(-1, 1, 1);
        pointers.Add(cursor);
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
