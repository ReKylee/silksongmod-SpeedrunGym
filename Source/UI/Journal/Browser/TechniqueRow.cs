using System;
using SpeedrunGym.Display;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class TechniqueRow {
    private static readonly Color Unpinned = new(.70f, .75f, .80f, .5f);
    private readonly JournalArt art;
    private readonly string searchText;
    private readonly Text title;
    private readonly Image active, star, tick;
    internal readonly Technique Entry;
    internal readonly RectTransform Root;
    internal readonly Button Track;

    internal TechniqueRow(RectTransform parent, JournalControls controls, Technique entry,
        Action<TechniqueRow> select, Action<Technique> pin, Action<TechniqueRow> track) {
        Entry = entry;
        searchText = entry.SearchText;
        art = controls.Art;
        Root = Row(parent, entry.Name, 0);
        Root.Size(height: 60);
        active = Root.Frame(art[Motif.Button], opacity: .8f);
        controls.ActionButton(Root, entry.Name, () => select(this), out title, true).Size(0, 60, 1);
        title.alignment = TextAnchor.MiddleLeft;
        title.rectTransform.Fill(16, 0, 6);
        controls.Symbol(Root, "Pin", Motif.Star, () => pin(entry), out star, true).Size(46, 54);
        Track = controls.Symbol(Root, "Track", Motif.Empty, () => track(this), out tick, true);
        Track.Size(58, 54);
    }

    internal bool Matches(string[] terms) {
        foreach (string term in terms)
            if (searchText.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return true;
    }

    internal void Style(bool selected, bool tracking, bool pinned) {
        active.enabled = selected;
        title.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
        title.color = selected ? Gold : Ivory;
        tick.sprite = art[tracking ? Motif.Checked : Motif.Empty];
        tick.color = tracking ? Jade : Silver;
        ShowPin(pinned);
    }

    internal void ShowPin(bool pinned) => star.color = pinned ? Gold : Unpinned;
}
