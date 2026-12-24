using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class EntryPane {
    private readonly JournalControls controls;
    private readonly Settings settings;
    private readonly PracticeSession session;
    private readonly Action<Sequence> pin;
    private readonly ScrollPane body;
    private readonly TabButton practice, performance;
    private readonly Text title, description, goal, status;
    private readonly RectTransform instructions, rows, margins, resources;
    private readonly Image illustration;
    private readonly References links;
    private readonly HistoryView history;
    private readonly List<Variation> variants = [];
    private readonly Dictionary<Technique, float> positions = [];
    private readonly MarginControl input, landing;
    private Definition? current;
    private float contentWidth;
    private bool results;
    internal readonly RectTransform Root;

    internal EntryPane(RectTransform parent, JournalControls controls, Settings settings, PracticeSession session,
        Action<Sequence> pin) {
        this.controls = controls;
        this.settings = settings;
        this.session = session;
        this.pin = pin;
        var art = controls.Art;
        Root = Box(parent, "Technique");
        Root.Frame(art[Motif.Panel]);
        illustration = Box(Root, "Ability").Paint(art[Motif.Wings], Ivory);
        illustration.rectTransform.At(Vector2.up, 26, -18, 76, 76);
        title = controls.Heading(Root, "", 30, TextAnchor.MiddleLeft);
        title.rectTransform.TopRow(10, 58);
        title.rectTransform.offsetMin += new Vector2(118, 0);
        title.rectTransform.offsetMax -= new Vector2(24, 0);
        title.resizeTextForBestFit = true;
        title.resizeTextMinSize = 21;
        title.resizeTextMaxSize = 30;
        var tabs = Row(Root, "Views", 10, alignment: TextAnchor.MiddleLeft);
        tabs.TopRow(64, 44, 92);
        practice = controls.Tab(tabs, "Practice", () => Switch(false), 19);
        performance = controls.Tab(tabs, "Performance", () => Switch(true), 19);
        practice.Button.Size(160, 44);
        performance.Button.Size(204, 44);
        body = new ScrollPane(Root, "Entry", 16);
        body.Root.Fill(26, 122, 12, 22);
        instructions = Column(body.Content, "Practice", 12);
        rows = Column(instructions, "Variations", 8);
        description = art.Text(instructions, "", 20, Ivory, TextAnchor.MiddleCenter);
        goal = art.Text(instructions, "", 18, Silver, TextAnchor.MiddleCenter);
        status = art.Text(instructions, "", 17, Gold, TextAnchor.MiddleCenter);

        margins = Row(body.Content, "Margins", 18, 12);
        margins.Frame(art[Motif.Readout]);
        var fields = Column(margins, "Timing", 4);
        fields.Size(0, grow: 1);
        input = new MarginControl(fields, controls, "Input margin", RefreshHistory);
        landing = new MarginControl(fields, controls, "Landing margin", RefreshHistory);
        controls.Symbol(margins, "Restore default margins", Motif.Reset, ResetMargins, out _).Size(46, 44);

        history = new HistoryView(body.Content, controls, Clear, () => Switch(true));
        resources = Column(body.Content, "Sources", 2, 10);
        resources.Frame(art[Motif.Readout]);
        links = new References(resources, controls);
        Root.SetVisible(false);
    }

    internal void Bind(Definition? definition, float width) {
        if (current != definition) {
            SavePosition();
            current = definition;
        }
        Root.SetVisible(current != null);
        if (current == null) return;
        contentWidth = width - 54;
        title.text = current.Name;
        description.text = current.Description;
        goal.text = current.Target;
        goal.SetVisible(current.Target.Length > 0);
        status.text = Availability(current.Key);
        status.SetVisible(status.text.Length != 0);
        RefreshBindings();
        links.Bind(current.Resources);
        ShowMargins();
        Show();
    }

    private string Availability(Technique key) {
        var capabilities = session.Capabilities;
        if (key == Technique.SawtoothTurnaround) return capabilities.CircletTurnaround switch {
            Support.Unsupported => "The extra hit is unavailable on this version.",
            Support.Unknown => "Extra hit support is unknown on this version.",
            _ => ""
        };

        var hero = HeroController.UnsafeInstance;
        if (!hero || !hero.isActiveAndEnabled) return "";
        if (key is Technique.NeutralPogo or Technique.PogoDash &&
            hero.Config && hero.Config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike)
            return "Equip a crest with a downspike to practice this pogo.";
        if (key != Technique.WallJump || hero.playerData == null || hero.playerData.hasBrolly) return "";
        return capabilities.CloaklessWalljumpQueue switch {
            Support.Unsupported => "Queued walljumps require Drifter’s Cloak on this version.",
            Support.Unknown => "Without Drifter’s Cloak, only confirmed walljumps can be measured.",
            _ => ""
        };
    }

    internal void SavePosition() {
        if (current != null && !results && Root.gameObject.activeInHierarchy)
            positions[current.Key] = body.Scroll.verticalNormalizedPosition;
    }

    internal void SetArt(Illustrations icons) {
        if (current != null) illustration.sprite = icons.Get(current.Icon);
    }

    internal void RefreshBindings() {
        if (current == null) return;
        for (int i = 0; i < current.Inputs.Count; i++) {
            if (i == variants.Count) variants.Add(new Variation(rows, controls, pin));
            var sequence = current.Inputs[i];
            variants[i].Bind(sequence, current.Inputs.Count > 1);
        }
        for (int i = current.Inputs.Count; i < variants.Count; i++) variants[i].Root.SetVisible(false);
        ShowPins();
    }

    internal void ShowPins() {
        foreach (var view in variants) view.ShowPin(session.Pinned);
    }

    private void Switch(bool detailed) {
        if (current == null) return;
        SavePosition();
        results = detailed;
        Show();
        ActiveButton.Select();
    }

    private Button ActiveButton => results ? performance.Button : practice.Button;

    private void Show() {
        if (current == null) return;
        practice.Select(!results);
        performance.Select(results);
        instructions.SetVisible(!results);
        resources.SetVisible(!results && current.Resources.Count > 0);
        RefreshHistory();
        body.Restore(!results && positions.TryGetValue(current.Key, out var saved) ? saved : 1);
    }

    private void Clear() {
        if (current == null) return;
        session[current.Key].Clear();
        session.Hint(current.Key, null);
        Show();
        ActiveButton.Select();
    }

    internal void RefreshHistory() {
        if (current != null) history.Show(session, current.Key, results, contentWidth);
    }

    private void ShowMargins() {
        var entry = settings[current!.Key];
        input.Bind(entry.MarginMs);
        landing.Bind(entry.LandingMarginMs);
        margins.SetVisible(entry.MarginMs != null || entry.LandingMarginMs != null);
    }

    private void ResetMargins() {
        var entry = settings[current!.Key];
        if (entry.MarginMs is { } first) first.Value = (float)first.DefaultValue;
        if (entry.LandingMarginMs is { } second) second.Value = (float)second.DefaultValue;
        ShowMargins();
        RefreshHistory();
    }

    private sealed class MarginControl {
        private readonly RectTransform root;
        private readonly Text label;
        private readonly Slider slider;
        private ConfigEntry<float>? setting;

        internal MarginControl(RectTransform parent, JournalControls controls, string title, Action update) {
            root = Row(parent, title);
            controls.Art.Text(root, title).Size(152, 40);
            label = controls.Art.Text(root, "", 17, Gold, TextAnchor.MiddleRight);
            slider = controls.Slider(root, 0, 250, value => {
                if (setting == null) return;
                setting.Value = value;
                label.text = $"{value:0.#} ms";
                update();
            });
            label.Size(86, 40);
            label.transform.SetAsLastSibling();
        }

        internal void Bind(ConfigEntry<float>? entry) {
            setting = entry;
            root.SetVisible(entry != null);
            if (entry == null) return;
            slider.SetValueWithoutNotify(entry.Value);
            label.text = $"{entry.Value:0.#} ms";
        }
    }

    private sealed class Variation {
        internal readonly RectTransform Root;
        private readonly PromptStrip strip;
        private readonly Text caption;
        private readonly Button button;
        private readonly Image star;
        private Sequence sequence = null!;

        internal Variation(RectTransform parent, JournalControls ui, Action<Sequence> pin) {
            Root = Row(parent, "Variation", 4);
            button = ui.Symbol(Root, "Pin variation", Motif.Star, () => pin(sequence), out star, true);
            button.Size(36, 42);
            caption = ui.Art.Text(Root, "", 17, Gold);
            caption.Size(124, 54);
            strip = new PromptStrip(Root, ui.Art, false);
            strip.Root.Size(grow: 1);
        }

        internal void Bind(Sequence sequence, bool showPin) {
            Root.SetVisible(true);
            this.sequence = sequence;
            caption.text = sequence.Label;
            caption.SetVisible(sequence.Label.Length > 0);
            button.SetVisible(showPin);
            strip.Bind(sequence);
        }

        internal void ShowPin(Sequence? current) => star.color = current == sequence ? Gold : Silver;
    }
}
