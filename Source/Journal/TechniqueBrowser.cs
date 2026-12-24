using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class TechniqueBrowser {
    private readonly Settings settings;
    private readonly PracticeSession session;
    private readonly JournalControls controls;
    private readonly Illustrations icons;
    private readonly EntryPane entry;
    private readonly ScrollPane list;
    private readonly Button all, enabled, clear;
    private readonly Text allText, enabledText, none;
    private readonly RectTransform sidebar;
    private readonly List<Section> sections = [];
    private readonly Dictionary<Category, Page> pages = [];
    private readonly List<Item> visible = [];
    private Page page = null!;
    private float width;
    internal readonly RectTransform Root;
    internal readonly InputField Search;

    private sealed class Page(Category category) {
        internal readonly Category Category = category;
        internal Item? Current;
        internal string Query = "";
        internal bool Tracked;
        internal float Position = 1;
    }

    private sealed class Section(RectTransform root, Image icon, Definition first) {
        internal readonly RectTransform Root = root;
        internal readonly Image Icon = icon;
        internal readonly Definition First = first;
        internal readonly List<Item> Items = [];
    }

    internal TechniqueBrowser(RectTransform parent, Settings settings, PracticeSession session,
        JournalControls controls, Illustrations icons) {
        this.settings = settings;
        this.session = session;
        this.controls = controls;
        this.icons = icons;
        Root = Box(parent, "Techniques");
        Root.Fill();
        sidebar = Box(Root, "Index");
        sidebar.anchorMin = Vector2.zero;
        sidebar.anchorMax = Vector2.up;
        sidebar.pivot = Left;
        sidebar.offsetMin = Vector2.zero;
        sidebar.offsetMax = Vector2.zero;
        Search = CreateSearch();
        clear = controls.Symbol(sidebar, "Clear search", Motif.Close, () => {
            Search.text = "";
            Search.Select();
        }, out _);
        ((RectTransform)clear.transform).At(Vector2.one, 0, 0, 46, 46);

        var filters = Row(sidebar, "Filters", 4);
        filters.TopRow(54, 42);
        all = controls.ActionButton(filters, "All", () => Filter(false), out allText);
        all.Size(0, 42, 1);
        enabled = controls.ActionButton(filters, "Enabled", () => Filter(true), out enabledText);
        enabled.Size(0, 42, 1);
        var labels = Row(sidebar, "Labels", 0);
        labels.TopRow(106, 28);
        controls.Art.Text(labels, "Technique", 16, Silver).Size(0, 26, 1);
        controls.Art.Text(labels, "Pin", 16, Silver, TextAnchor.MiddleCenter).Size(46, 26);
        controls.Art.Text(labels, "Track", 16, Silver, TextAnchor.MiddleCenter).Size(58, 26);
        Box(labels, "Gutter").Size(16, 1);
        list = new ScrollPane(sidebar, "List", 6);
        list.Root.Fill(top: 136);
        none = controls.Art.Text(list.Content, "", 18, Silver, TextAnchor.MiddleCenter);
        foreach (var item in Catalog.All) {
            var section = sections.Find(s => s.First.Category == item.Category && s.First.Group == item.Group);
            if (section == null) {
                var group = Column(list.Content, item.Group, 2);
                var header = Row(group, "Group", 10, alignment: TextAnchor.MiddleLeft);
                var image = Box(header, "Icon").Paint(controls.Art[Motif.Wings], Ivory);
                image.Size(36, 36);
                controls.Heading(header, item.Group, 20, TextAnchor.MiddleLeft).Size(0, 48, 1);
                section = new Section(group, image, item);
                sections.Add(section);
            }
            section.Items.Add(new Item(this, section.Root, item));
        }
        entry = new EntryPane(Root, controls, settings, session, Pin);
        Search.onValueChanged.AddListener(query => {
            page.Query = query;
            Refresh();
        });
    }

    private InputField CreateSearch() {
        var box = Box(sidebar, "Search");
        box.TopRow(0, 46);
        box.offsetMax -= new Vector2(54, 0);
        Box(box, "Search icon").Paint(controls.Art[Motif.Search], Ivory).rectTransform.At(Left, 12, 0, 22, 22);
        var input = box.gameObject.AddComponent<InputField>();
        JournalControls.Style(input, box.Frame(controls.Art[Motif.Button], true));
        var text = controls.Art.Text(box, "");
        var hint = controls.Art.Text(box, "Search techniques", 18, Silver);
        text.rectTransform.Fill(46, 0, 12);
        hint.rectTransform.Fill(46, 0, 12);
        input.textComponent = text;
        input.placeholder = hint;
        input.characterLimit = 96;
        return input;
    }

    internal void Open(Category category, float available) {
        if (!pages.TryGetValue(category, out page!)) pages.Add(category, page = new Page(category));
        Search.SetTextWithoutNotify(page.Query);
        float index = Mathf.Clamp(available * .32f, 380, 494);
        width = available - index - 22;
        sidebar.sizeDelta = new Vector2(index, 0);
        entry.Root.Fill(index + 22);
        Refresh();
        list.Restore(page.Position);
    }

    internal void Leave() {
        if (page == null) return;
        page.Position = list.Scroll.verticalNormalizedPosition;
        entry.SavePosition();
        Search.DeactivateInputField();
    }

    internal void RefreshArt() {
        if (!Root.gameObject.activeInHierarchy || page == null) return;
        foreach (var section in sections)
            if (section.Root.gameObject.activeSelf) section.Icon.sprite = icons.Get(section.First.Icon);
        entry.SetArt(icons);
    }

    internal void RefreshBindings() => entry.RefreshBindings();
    internal void RefreshHistory() => entry.RefreshHistory();

    private void Filter(bool tracked) {
        page.Tracked = tracked;
        Refresh();
    }

    private void Refresh(Item? changed = null) {
        visible.Clear();
        string[] terms = page.Query.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        clear.SetVisible(terms.Length > 0);
        int total = 0, tracked = 0, pick = 0, focus = -1;
        Item? first = null;
        foreach (var section in sections) {
            if (section.First.Category != page.Category) {
                section.Root.SetVisible(false);
                continue;
            }
            int start = visible.Count;
            foreach (var item in section.Items) {
                bool match = Matches(item.Data.SearchText, terms);
                bool on = settings[item.Data.Key].Enabled.Value;
                if (match) total++;
                if (match && on) tracked++;
                bool include = match && (!page.Tracked || on);
                item.Root.SetVisible(include);
                if (item == page.Current) pick = visible.Count;
                if (!include) {
                    if (item == changed) focus = visible.Count;
                    continue;
                }
                if (on) first ??= item;
                visible.Add(item);
            }
            section.Root.SetVisible(visible.Count > start);
        }

        allText.text = $"All  {total}";
        enabledText.text = $"Enabled  {tracked}";
        allText.color = page.Tracked ? Ivory : Gold;
        enabledText.color = page.Tracked ? Gold : Ivory;
        none.SetVisible(visible.Count == 0);
        none.text = total == 0 ? "No matches. Try a shorter search." : "Choose All to see untracked techniques.";
        Item? selected = visible.Count == 0 ? null : page.Current == null ? first ?? visible[0]
            : visible[Math.Min(pick, visible.Count - 1)];
        Select(selected);
        RefreshArt();
        if (focus >= 0) {
            var next = visible.Count == 0 ? all : visible[Math.Min(focus, visible.Count - 1)].Track;
            next.Select();
        }
    }

    private static bool Matches(string text, string[] terms) {
        foreach (string term in terms)
            if (text.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0) return false;
        return true;
    }

    private void Select(Item? selected) {
        page.Current = selected;
        foreach (var row in visible) row.Style(row == selected, settings[row.Data.Key].Enabled.Value, session.Progress.Selected);
        entry.Bind(selected?.Data, width);
        entry.SetArt(icons);
    }

    private void Pin(Sequence sequence) {
        settings.SelectPin(sequence);
        foreach (var row in visible) row.ShowPin(session.Progress.Selected);
        entry.ShowPins();
    }

    private sealed class Item {
        internal readonly RectTransform Root;
        internal readonly Button Track;
        internal readonly Definition Data;
        private readonly Text name;
        private readonly Image active, pin, tick;
        private readonly JournalArt uiArt;

        internal Item(TechniqueBrowser owner, RectTransform parent, Definition definition) {
            Data = definition;
            var ui = owner.controls;
            uiArt = ui.Art;
            Root = Row(parent, Data.Name, 0);
            Root.Size(height: 60);
            active = Root.Frame(ui.Art[Motif.Button], opacity: .8f);
            var select = ui.ActionButton(Root, Data.Name, () => owner.Select(this), out name, true);
            select.Size(0, 60, 1);
            name.alignment = TextAnchor.MiddleLeft;
            name.rectTransform.Fill(16, 0, 6);
            ui.Symbol(Root, "Pin", Motif.Star, () => {
                var current = owner.session.Progress.Selected;
                owner.Pin(current?.Technique == Data.Key ? current : Data.Inputs[0]);
            }, out pin, true).Size(46, 54);
            Track = ui.Symbol(Root, "Track", Motif.Empty, () => {
                var setting = owner.settings[Data.Key].Enabled;
                setting.Value = !setting.Value;
                owner.Refresh(this);
            }, out tick, true);
            Track.Size(58, 54);
        }

        internal void Style(bool selected, bool tracking, Sequence? current) {
            active.enabled = selected;
            name.fontStyle = selected ? FontStyle.Bold : FontStyle.Normal;
            name.color = selected ? Gold : Ivory;
            tick.sprite = tracking ? uiArt[Motif.Checked] : uiArt[Motif.Empty];
            tick.color = tracking ? Jade : Silver;
            ShowPin(current);
        }

        internal void ShowPin(Sequence? current) =>
            pin.color = current?.Technique == Data.Key ? Gold : new Color(.70f, .75f, .80f, .5f);
    }
}
