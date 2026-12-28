using System;
using SpeedrunGym.Display;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class TechniqueRow {
    internal const int ToggleWidth = 108;
    private const int Height = 52;
    private static readonly Color Inactive = new(.70f, .75f, .80f, .55f);
    private readonly JournalArt art;
    private readonly string searchText;
    private readonly Text title;
    private readonly Image highlight, cursor, star, tick;
    internal readonly Technique Entry;
    internal readonly RectTransform Root;
    internal readonly Button Track;

    internal TechniqueRow(RectTransform parent, JournalControls controls, Technique entry,
        Action<TechniqueRow> select, Action<Technique> pin, Action<TechniqueRow> track) {
        Entry = entry;
        searchText = entry.SearchText;
        art = controls.Art;
        Root = Row(parent, entry.Name, 0);
        Root.Size(height: Height);
        highlight = Root.Paint(null, new Color(Gold.r, Gold.g, Gold.b, .07f));
        highlight.enabled = false;
        controls.ActionButton(Root, entry.Name, () => select(this), out title, true).Size(0, Height, 1);
        title.alignment = TextAnchor.MiddleLeft;
        title.Fit(15, 23);
        title.rectTransform.Fill(42, 0, 4);
        cursor = Box(title.transform, "Selected").Paint(art.Selector, Ivory);
        cursor.rectTransform.At(Left, -42, 0, 42, 42);
        cursor.enabled = false;
        controls.Symbol(Root, "Pin", Motif.Star, () => pin(entry), out star, true).Size(ToggleWidth, Height);
        Track = controls.Symbol(Root, "Track", Motif.Empty, () => track(this), out tick, true);
        Track.Size(ToggleWidth, Height);
        star.rectTransform.sizeDelta = tick.rectTransform.sizeDelta = new Vector2(30, 30);
    }

    internal bool Matches(string[] terms) {
        foreach (string term in terms)
            if (searchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return true;
    }

    internal void Highlight(bool selected) {
        highlight.enabled = selected;
        cursor.sprite = art.Selector;
        cursor.enabled = selected;
        title.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
        title.color = selected ? Gold : Ivory;
    }

    internal void ShowTracking(bool tracking) {
        tick.sprite = art[tracking ? Motif.Checked : Motif.Empty];
        tick.color = tracking ? Jade : Inactive;
    }

    internal void ShowPin(bool pinned) => star.color = pinned ? Gold : Inactive;
}
