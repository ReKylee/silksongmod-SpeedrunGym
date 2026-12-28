using System;
using System.Collections.Generic;
using SpeedrunGym.Configuration;
using SpeedrunGym.Display;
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
    private readonly GlyphImage illustration;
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
        var spine = JournalControls.Rule(Root);
        spine.anchorMin = Vector2.zero;
        spine.anchorMax = Vector2.up;
        spine.offsetMin = new Vector2(0, 8);
        spine.offsetMax = new Vector2(2, -8);
        foreach (var end in new[] { Top, Bottom }) {
            var tip = Box(spine, "Tip").Paint(null, Gold).rectTransform;
            tip.At(end, 0, 0, 7, 7);
            tip.localRotation = Quaternion.Euler(0, 0, 45);
        }

        var tabs = Row(Root, "Views", 40);
        tabs.TopRow(0, 44);
        practice = controls.Tab(tabs, "Practice", () => Switch(false), 25);
        performance = controls.Tab(tabs, "Performance", () => Switch(true), 25);
        practice.Button.Size(186, 44);
        performance.Button.Size(248, 44);
        var heading = Row(Root, "Technique title", 18);
        heading.TopRow(55, 96, 32);
        illustration = art.Illustration(heading, "Ability", 184, 90);
        title = controls.Heading(heading, "", 50);
        title.Fit(22, 50);
        title.Size(height: 89);

        // The last charts can extend below every focusable control in the entry.
        body = new ScrollPane(Root, "Entry", 20, focusScrollbar: true);
        body.Root.Fill(30, 168, 10, 12);
        instructions = Column(body.Content, "Practice", 36);
        description = art.Text(instructions, "", 24, Ivory, TextAnchor.MiddleCenter);
        sequences = new SequenceList(instructions, controls, sequence => {
            if (current != null) pin(new Selection(current, sequence));
        });
        goal = art.Text(instructions, "", 22, Silver, TextAnchor.MiddleCenter);
        status = art.Text(instructions, "", 20, Gold, TextAnchor.MiddleCenter);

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
        contentWidth = width - 56;
        title.text = entry.Name;
        description.text = entry.Description;
        goal.text = entry.Target;
        goal.SetVisible(entry.Target.Length > 0);
        status.text = entry.AvailabilityWarning?.Invoke() ?? "";
        status.SetVisible(status.text.Length > 0);
        RefreshBindings();
        margins.Bind(settings[entry]);
        links.Bind(entry.Resources, contentWidth);
        Show();
    }

    internal void SavePosition() {
        if (current != null && !detailed && Root.gameObject.activeInHierarchy)
            positions[current] = body.Position;
    }

    internal void SetArt(Illustrations icons) {
        if (current != null) icons.Draw(illustration, current.Icon);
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
