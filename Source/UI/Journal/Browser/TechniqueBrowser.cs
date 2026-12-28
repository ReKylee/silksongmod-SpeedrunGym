using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Filters a category in place. Rows keep their input focus and pin buttons across searches.
/// </summary>
internal sealed class TechniqueBrowser {
    private readonly Settings settings;
    private readonly Illustrations icons;
    private readonly EntryPane entry;
    private readonly ScrollPane list;
    private readonly Button all, clear;
    private readonly Text allText, enabledText, none;
    private readonly RectTransform sidebar;
    private readonly Dictionary<Category, Page> pages = [];
    private readonly List<TechniqueRow> visible = [];
    private Page page = null!;
    private float width;
    internal readonly RectTransform Root;
    internal readonly InputField Search;

    private sealed class Page {
        internal readonly List<Section> Sections = [];
        internal TechniqueRow? Selected;
        internal string Query = "";
        internal bool EnabledOnly;
        internal float Position = 1;
    }

    private sealed record Section(RectTransform Root, Image Icon, string Sprite, List<TechniqueRow> Items);

    internal TechniqueBrowser(RectTransform parent, Settings settings, Training training,
        JournalControls controls, Illustrations icons) {
        this.settings = settings;
        this.icons = icons;
        Root = Box(parent, "Techniques");
        sidebar = Box(Root, "Index");
        sidebar.anchorMin = Vector2.zero;
        sidebar.anchorMax = Vector2.up;
        sidebar.pivot = Left;
        sidebar.offsetMin = sidebar.offsetMax = Vector2.zero;
        Search = CreateSearch(controls.Art);
        clear = controls.Symbol(sidebar, "Clear search", Motif.Close, () => {
            Search.text = "";
            Search.Select();
        }, out _);
        ((RectTransform)clear.transform).At(Vector2.one, 0, 0, 46, 46);

        var filters = Row(sidebar, "Filters", 4);
        filters.TopRow(54, 42);
        all = controls.ActionButton(filters, "All", () => Filter(false), out allText);
        all.Size(0, 42, 1);
        controls.ActionButton(filters, "Enabled", () => Filter(true), out enabledText).Size(0, 42, 1);

        var labels = Row(sidebar, "Labels", 0);
        labels.TopRow(106, 28);
        controls.Art.Text(labels, "Technique", 16, Silver).Size(0, 26, 1);
        controls.Art.Text(labels, "Pin", 16, Silver, TextAnchor.MiddleCenter).Size(46, 26);
        controls.Art.Text(labels, "Track", 16, Silver, TextAnchor.MiddleCenter).Size(58, 26);
        Box(labels, "Gutter").Size(16, 1);
        list = new ScrollPane(sidebar, "List", 6);
        list.Root.Fill(top: 136);
        none = controls.Art.Text(list.Content, "", 18, Silver, TextAnchor.MiddleCenter);
        BuildIndex(controls);
        entry = new EntryPane(Root, controls, settings, training, SelectPin);
        Search.onValueChanged.AddListener(query => {
            page.Query = query;
            Refresh();
            list.Restore(1);
        });
    }

    private void BuildIndex(JournalControls controls) {
        foreach (var category in Catalog.All.GroupBy(item => item.Category)) {
            var chapter = new Page();
            pages.Add(category.Key, chapter);
            foreach (var group in category.GroupBy(item => item.Group)) {
                var body = Column(list.Content, group.Key, 2);
                var header = Row(body, "Group", 10, alignment: TextAnchor.MiddleLeft);
                var icon = Box(header, "Icon").Paint(controls.Art[Motif.Wings], Ivory);
                icon.Size(36, 36);
                controls.Heading(header, group.Key, 20, TextAnchor.MiddleLeft).Size(0, 48, 1);

                var section = new Section(body, icon, group.First().Icon, []);
                chapter.Sections.Add(section);
                foreach (var item in group)
                    section.Items.Add(new TechniqueRow(body, controls, item, Select, TogglePin, ToggleTracking));
                body.SetVisible(false);
            }
        }
    }

    private InputField CreateSearch(JournalArt art) {
        var box = Box(sidebar, "Search");
        box.TopRow(0, 46);
        box.offsetMax -= new Vector2(54, 0);
        Box(box, "Search icon").Paint(art[Motif.Search], Ivory).rectTransform.At(Left, 12, 0, 22, 22);
        var field = box.gameObject.AddComponent<InputField>();
        // Let the D-pad move past search. Submit or click to start typing.
        field.shouldActivateOnSelect = false;
        JournalControls.Style(field, box.Frame(art[Motif.Button], true));
        field.textComponent = art.Text(box, "");
        field.placeholder = art.Text(box, "Search techniques", 18, Silver);
        field.textComponent.rectTransform.Fill(46, 0, 12);
        field.placeholder.rectTransform.Fill(46, 0, 12);
        field.characterLimit = 96;
        return field;
    }

    internal void Open(Category category, float available) {
        if (!pages.TryGetValue(category, out var next)) pages.Add(category, next = new Page());
        if (page != null && page != next)
            foreach (var section in page.Sections) section.Root.SetVisible(false);
        page = next;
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
        page.Position = list.Position;
        entry.SavePosition();
        Search.DeactivateInputField();
    }

    internal void RefreshArt() {
        if (!Root.gameObject.activeInHierarchy || page == null) return;
        RefreshSectionIcons();
        entry.SetArt(icons);
    }

    private void RefreshSectionIcons() {
        foreach (var section in page.Sections)
            if (section.Root.gameObject.activeSelf) section.Icon.sprite = icons.Get(section.Sprite);
    }

    internal void RefreshBindings() => entry.RefreshBindings();
    internal void RefreshHistory() => entry.RefreshHistory();

    private void Filter(bool enabledOnly) {
        page.EnabledOnly = enabledOnly;
        Refresh();
        list.Restore(1);
    }

    private void Refresh() {
        visible.Clear();
        string[] terms = page.Query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        clear.SetVisible(page.Query.Length > 0);
        int total = 0, tracked = 0, selection = 0;
        TechniqueRow? firstEnabled = null;
        foreach (var section in page.Sections) {
            int start = visible.Count;
            foreach (var row in section.Items) {
                if (row == page.Selected) selection = visible.Count;
                bool on = settings[row.Entry].Enabled.Value;
                bool match = row.Matches(terms);
                if (match) total++;
                if (match && on) tracked++;
                bool include = match && (!page.EnabledOnly || on);
                row.Root.SetVisible(include);
                if (!include) continue;
                if (on) firstEnabled ??= row;
                visible.Add(row);
            }
            section.Root.SetVisible(visible.Count > start);
        }
        allText.text = $"All  {total}";
        enabledText.text = $"Enabled  {tracked}";
        allText.color = page.EnabledOnly ? Ivory : Gold;
        enabledText.color = page.EnabledOnly ? Gold : Ivory;
        none.SetVisible(visible.Count == 0);
        none.text = total == 0 ? "No matches. Try a shorter search." : "Choose All to see untracked techniques.";
        var selected = visible.Count == 0 ? null : page.Selected == null
            ? firstEnabled ?? visible[0] : visible[Math.Min(selection, visible.Count - 1)];
        Select(selected);
        RefreshSectionIcons();
    }

    private void Select(TechniqueRow? selected) {
        page.Selected = selected;
        var pinned = settings.Pinned?.Technique;
        foreach (var row in visible)
            row.Style(row == selected, settings[row.Entry].Enabled.Value, row.Entry == pinned);
        entry.Bind(selected?.Entry, width);
        entry.SetArt(icons);
    }

    private void ToggleTracking(TechniqueRow row) {
        var tracked = settings[row.Entry].Enabled;
        tracked.Value = !tracked.Value;
        int index = visible.IndexOf(row);
        Refresh();
        if (index >= 0 && !row.Root.gameObject.activeSelf)
            (visible.Count == 0 ? all : visible[Math.Min(index, visible.Count - 1)].Track).Select();
    }

    private void TogglePin(Technique item) {
        SelectPin(settings.Pinned is { } pin && pin.Technique == item ? pin : new Selection(item, item.Sequences[0]));
    }

    private void SelectPin(Selection selection) {
        settings.SelectPin(selection);
        var pinned = settings.Pinned?.Technique;
        foreach (var row in visible) row.ShowPin(row.Entry == pinned);
        entry.ShowPins();
    }
}
