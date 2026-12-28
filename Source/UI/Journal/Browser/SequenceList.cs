using System;
using System.Collections.Generic;
using SpeedrunGym.Display;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Reuses prompt strips when the selection changes. A technique with a single sequence
/// already has its pin button in the index.
/// </summary>
internal sealed class SequenceList {
    private readonly RectTransform root;
    private readonly JournalControls controls;
    private readonly Action<Sequence> pin;
    private readonly List<Variation> rows = [];

    internal SequenceList(RectTransform parent, JournalControls controls, Action<Sequence> pin) {
        root = Column(parent, "Variations", 18);
        this.controls = controls;
        this.pin = pin;
    }

    internal void Bind(IReadOnlyList<Sequence> sequences, Sequence? pinned) {
        while (rows.Count < sequences.Count) rows.Add(new Variation(root, controls, pin));
        for (int i = 0; i < rows.Count; i++) {
            rows[i].Root.SetVisible(i < sequences.Count);
            if (i < sequences.Count) rows[i].Bind(sequences[i], sequences.Count > 1);
        }
        ShowPin(pinned);
    }

    internal void ShowPin(Sequence? pinned) {
        foreach (var row in rows) row.ShowPin(pinned);
    }

    private sealed class Variation {
        private readonly PromptStrip strip;
        private readonly Text caption;
        private readonly Button button;
        private readonly Image star;
        private Sequence sequence = null!;
        internal readonly RectTransform Root;

        internal Variation(RectTransform parent, JournalControls ui, Action<Sequence> pin) {
            Root = Row(parent, "Variation", 4);
            button = ui.Symbol(Root, "Pin variation", Motif.Star, () => pin(sequence), out star, true);
            button.Size(36, 42);
            caption = ui.Art.Text(Root, "", 19, Ivory);
            caption.Size(116, 54);
            strip = new PromptStrip(Root, ui.Art, compact: false);
            strip.Root.Size(grow: 1);
        }

        internal void Bind(Sequence next, bool showPin) {
            sequence = next;
            caption.text = next.Label;
            caption.SetVisible(next.Label.Length > 0);
            button.SetVisible(showPin);
            strip.Bind(next);
        }

        internal void ShowPin(Sequence? current) => star.color = current == sequence ? Gold : Silver;
    }
}
