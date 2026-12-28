using System;
using System.Collections.Generic;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Shares the technique header, margins and history between the practice and performance views.
/// Each technique keeps its own reading position when the player changes chapters.
/// </summary>
internal sealed class EntryPane {
    private readonly Settings settings;
    private readonly Training training;
    private readonly HistoryView results;
    private readonly ScrollPane body;
    private readonly TabButton practice, performance;
    private readonly Text title, description, goal, status;
    private readonly RectTransform instructions;
    private readonly Image illustration;
    private readonly SequenceList sequences;
    private readonly References links;
    private readonly TimingMargins margins;
    private readonly Dictionary<Technique, float> positions = [];
    private Technique? current;
    private float contentWidth;
    private bool detailed;
    internal readonly RectTransform Root;

    internal EntryPane(RectTransform parent, JournalControls controls, Settings settings, Training training,
        Action<Selection> pin) {
        this.settings = settings;
        this.training = training;
        var art = controls.Art;
        Root = Box(parent, "Technique");
        Root.Frame(art[Motif.Panel]);
        illustration = Box(Root, "Ability").Paint(art[Motif.Wings], Ivory);
        illustration.rectTransform.At(Vector2.up, 26, -18, 76, 76);
        title = controls.Heading(Root, "", 30, TextAnchor.MiddleLeft);
        title.rectTransform.TopRow(10, 58);
        title.rectTransform.offsetMin += new Vector2(118, 0);
        title.rectTransform.offsetMax -= new Vector2(24, 0);
        title.Fit(21, 30);

        var tabs = Row(Root, "Views", 10, alignment: TextAnchor.MiddleLeft);
        tabs.TopRow(64, 44, 92);
        practice = controls.Tab(tabs, "Practice", () => Switch(false), 19);
        performance = controls.Tab(tabs, "Performance", () => Switch(true), 19);
        practice.Button.Size(160, 44);
        performance.Button.Size(204, 44);
        body = new ScrollPane(Root, "Entry", 16);
        body.Root.Fill(26, 122, 12, 22);
        instructions = Column(body.Content, "Practice", 12);
        sequences = new SequenceList(instructions, controls, sequence => {
            if (current != null) pin(new Selection(current, sequence));
        });
        description = art.Text(instructions, "", 20, Ivory, TextAnchor.MiddleCenter);
        goal = art.Text(instructions, "", 18, Silver, TextAnchor.MiddleCenter);
        status = art.Text(instructions, "", 17, Gold, TextAnchor.MiddleCenter);

        margins = new TimingMargins(body.Content, controls, UpdateMargins);
        results = new HistoryView(body.Content, controls, Clear, () => Switch(true));
        links = new References(body.Content, controls);
        Root.SetVisible(false);
    }

    internal void Bind(Technique? entry, float width) {
        if (current != entry) SavePosition();
        current = entry;
        Root.SetVisible(entry != null);
        if (entry == null) return;
        contentWidth = width - 54;
        title.text = entry.Name;
        description.text = entry.Description;
        goal.text = entry.Target;
        goal.SetVisible(entry.Target.Length > 0);
        status.text = Availability.Reason(entry) ?? "";
        status.SetVisible(status.text.Length > 0);
        RefreshBindings();
        margins.Bind(settings[entry]);
        links.Bind(entry.Resources);
        Show();
    }

    internal void SavePosition() {
        if (current != null && !detailed && Root.gameObject.activeInHierarchy)
            positions[current] = body.Position;
    }

    internal void SetArt(Illustrations icons) {
        if (current != null) illustration.sprite = icons.Get(current.Icon);
    }

    internal void RefreshBindings() {
        if (current != null) sequences.Bind(current.Sequences, PinnedSequence);
    }

    private Sequence? PinnedSequence => settings.Pinned is { } pin && pin.Technique == current ? pin.Sequence : null;

    internal void ShowPins() => sequences.ShowPin(PinnedSequence);

    private void Switch(bool expand) {
        SavePosition();
        detailed = expand;
        Show();
        ActiveTab.Button.Select();
    }

    private TabButton ActiveTab => detailed ? performance : practice;

    private void Show() {
        if (current == null) return;
        practice.Select(!detailed);
        performance.Select(detailed);
        instructions.SetVisible(!detailed);
        links.Root.SetVisible(!detailed && current.Resources.Count > 0);
        RefreshHistory();
        body.Restore(!detailed && positions.TryGetValue(current, out var saved) ? saved : 1);
    }

    private void Clear() {
        if (current == null) return;
        training.History[current].Clear();
        Show();
        ActiveTab.Button.Select();
    }

    internal void RefreshHistory() {
        if (current != null) results.Show(training, settings, current, detailed, contentWidth);
    }

    private void UpdateMargins() {
        if (current != null) results.UpdateMargins(training.History[current], settings[current], detailed);
    }
}
