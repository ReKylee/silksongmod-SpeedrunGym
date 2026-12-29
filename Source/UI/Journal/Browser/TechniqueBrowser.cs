using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Configuration;
using SpeedrunGym.Display;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Each chapter keeps its query, filters, selection and scroll position between visits.
/// </summary>
internal sealed class TechniqueBrowser {
    private const KeyCode PinnedKey = KeyCode.P;
    private const KeyCode TrackedKey = KeyCode.T;
    private const int SearchHeight = 52;
    private const int HeaderHeight = 50;
    private const float DividerHeight = 1.5f;
    private readonly Settings settings;
    private readonly Illustrations icons;
    private readonly EntryPane entry;
    private readonly ScrollPane list;
    private readonly Button pinnedFilter, trackedFilter, clear;
    private readonly Text pinnedLabel, trackedLabel, none;
    private readonly RectTransform sidebar, empty;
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
        internal bool PinnedOnly, TrackedOnly;
        internal float? Position;
    }

    private sealed record Section(RectTransform Root, GlyphImage Icon, string Sprite, List<TechniqueRow> Items);

    internal TechniqueBrowser(RectTransform parent, Settings settings, Training training,
        JournalControls controls) {
        this.settings = settings;
        icons = controls.Art.Icons;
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
        }, out _, plain: true);
        ((RectTransform)clear.transform).At(Vector2.one, 0, 0, SearchHeight, SearchHeight);

        var labels = Row(sidebar, "Columns", 0);
        labels.TopRow(SearchHeight, HeaderHeight);
        controls.Art.Text(labels, "Technique", 20, Silver).Size(0, HeaderHeight, 1);
        pinnedFilter = FilterButton($"Pinned ({PinnedKey})", TogglePinnedFilter, out pinnedLabel);
        trackedFilter = FilterButton($"Tracked ({TrackedKey})", ToggleTrackedFilter, out trackedLabel);
        Box(labels, "Scroll bar space").Size(16, 1);
        JournalControls.Rule(sidebar).TopRow(SearchHeight + HeaderHeight, DividerHeight);

        Button FilterButton(string name, Action toggle, out Text label) {
            var button = controls.ActionButton(labels, name, toggle, out label, plain: true);
            button.Size(TechniqueRow.ToggleWidth, HeaderHeight);
            label.rectTransform.Fill(2, 8, 2, 8);
            label.Fit(16, 20);
            return button;
        }

        list = new ScrollPane(sidebar, "List", 2);
        list.Root.Fill(top: SearchHeight + HeaderHeight + DividerHeight);
        empty = Column(list.Content, "Empty", 6, 12);
        none = controls.Art.Text(empty, "", 18, Silver, TextAnchor.MiddleCenter);
        controls.ActionButton(empty, "Show all techniques", ShowAll, out _, plain: true).Size(height: 40);
        BuildIndex(controls);
        entry = new EntryPane(Root, controls, settings, training, SelectPin);
        Search.onValueChanged.AddListener(query => {
            page.Query = query;
            ApplyFilters();
        });
    }

    private void BuildIndex(JournalControls controls) {
        foreach (var category in Catalog.All.GroupBy(item => item.Category)) {
            var chapter = new Page();
            pages.Add(category.Key, chapter);
            foreach (var group in category.GroupBy(item => item.Group)) {
                var body = Column(list.Content, group.Key.Name, 0);
                var header = Row(body, "Group", 14, alignment: TextAnchor.MiddleLeft);
                var icon = controls.Art.Illustration(header, "Icon", 96, 48);
                var title = controls.Heading(header, group.Key.Name, 25, TextAnchor.MiddleLeft);
                title.color = Gold;
                title.Size(height: 54);
                JournalControls.Rule(header).Size(0, DividerHeight, 1);

                var section = new Section(body, icon, group.Key.Icon, []);
                chapter.Sections.Add(section);
                foreach (var item in group)
                    section.Items.Add(new TechniqueRow(body, controls, item, Select, TogglePin, ToggleTracking));
                body.SetVisible(false);
            }
        }
    }

    private InputField CreateSearch(JournalArt art) {
        var box = Box(sidebar, "Search");
        box.TopRow(0, SearchHeight);
        var icon = Box(box, "Search icon").Paint(art[Motif.Search], Ivory);
        icon.rectTransform.At(Left, 8, 0, 28, 28);
        var field = box.gameObject.AddComponent<InputField>();
        // Let the D-pad move past search. Submit or click to start typing.
        field.shouldActivateOnSelect = false;
        box.Paint(null, Color.clear, true);
        JournalControls.Style(field, icon);
        JournalControls.Rule(box).TopRow(SearchHeight - DividerHeight, DividerHeight);
        field.textComponent = art.Text(box, "", 23);
        field.placeholder = art.Text(box, "Search techniques", 23, Silver);
        field.textComponent.rectTransform.Fill(SearchHeight, 0, SearchHeight);
        field.placeholder.rectTransform.Fill(SearchHeight, 0, SearchHeight);
        field.characterLimit = 96;
        return field;
    }

    internal void Open(Category category, float available) {
        if (!pages.TryGetValue(category, out var next)) pages.Add(category, next = new Page());
        if (page != null && page != next)
            foreach (var section in page.Sections) section.Root.SetVisible(false);
        page = next;
        Search.SetTextWithoutNotify(page.Query);
        float index = Mathf.Clamp(available * .35f, 420, 570);
        width = available - index - 22;
        sidebar.sizeDelta = new Vector2(index, 0);
        entry.Root.Fill(index + 22);
        Refresh(reopening: true);
        list.Restore(page.Position ?? 1);
        if (!page.Position.HasValue && page.Selected != null) ScrollPane.Reveal(page.Selected.Root.gameObject);
    }

    internal void Leave() {
        if (page == null) return;
        page.Position = list.Position;
        entry.SavePosition();
        Search.DeactivateInputField();
    }

    internal void RefreshArt() {
        if (!Root || !Root.gameObject.activeInHierarchy || page == null) return;
        RefreshSectionIcons();
        entry.SetArt(icons);
        entry.RefreshBindings();
    }

    private void RefreshSectionIcons() {
        foreach (var section in page.Sections)
            if (section.Root.gameObject.activeSelf) icons.Draw(section.Icon, section.Sprite);
    }

    internal void RefreshBindings() => entry.RefreshBindings();
    internal void RefreshHistory() => entry.RefreshHistory();

    internal void HandleFilterShortcuts() {
        if (!Input.anyKeyDown) return;
        if (Input.GetKeyDown(PinnedKey)) TogglePinnedFilter();
        else if (Input.GetKeyDown(TrackedKey)) ToggleTrackedFilter();
    }

    private void TogglePinnedFilter() {
        page.PinnedOnly = !page.PinnedOnly;
        ApplyFilters();
        pinnedFilter.Select();
    }

    private void ToggleTrackedFilter() {
        page.TrackedOnly = !page.TrackedOnly;
        ApplyFilters();
        trackedFilter.Select();
    }

    private void ShowAll() {
        page.PinnedOnly = page.TrackedOnly = false;
        page.Query = "";
        Search.SetTextWithoutNotify(page.Query);
        ApplyFilters();
        Search.Select();
    }

    private void ApplyFilters() {
        Refresh();
        list.Restore(1);
    }

    private void Refresh(bool reopening = false) {
        visible.Clear();
        string[] terms = page.Query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        clear.SetVisible(page.Query.Length > 0);
        var pinned = settings.Pinned?.Technique;
        int selection = 0;
        TechniqueRow? firstEnabled = null;
        foreach (var section in page.Sections) {
            int start = visible.Count;
            foreach (var row in section.Items) {
                if (row == page.Selected) selection = visible.Count;
                bool tracked = settings[row.Entry].Enabled.Value;
                bool isPinned = row.Entry == pinned;
                bool include = (!page.PinnedOnly || isPinned) && (!page.TrackedOnly || tracked) && row.Matches(terms);
                row.Root.SetVisible(include);
                if (!include) continue;
                row.ShowTracking(tracked);
                row.ShowPin(isPinned);
                if (tracked) firstEnabled ??= row;
                visible.Add(row);
            }
            section.Root.SetVisible(visible.Count > start);
        }
        ShowFilter(pinnedLabel, page.PinnedOnly, Gold);
        ShowFilter(trackedLabel, page.TrackedOnly, Jade);
        empty.SetVisible(visible.Count == 0);
        if (visible.Count == 0) none.text = EmptyMessage(pinned);
        var selected = visible.Count == 0 ? null : page.Selected == null
            ? firstEnabled ?? visible[0] : visible[Math.Min(selection, visible.Count - 1)];
        if (reopening || selected != page.Selected) Select(selected);
        RefreshSectionIcons();
    }

    private static void ShowFilter(Text label, bool active, Color color) {
        label.color = active ? color : Ivory;
        label.fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
    }

    private string EmptyMessage(Technique? pinned) {
        if (page.PinnedOnly) {
            if (pinned == null) return "Select a star to pin a technique.";
            if (pages[pinned.Category] != page) return "Your pin is in another chapter.";
            if (page.TrackedOnly && !settings[pinned].Enabled.Value)
                return "Your pinned technique has tracking off.";
        }
        return string.IsNullOrWhiteSpace(page.Query)
            ? "Tick a technique to track it."
            : "No matches. Try a shorter search.";
    }

    private void Select(TechniqueRow? selected) {
        page.Selected?.Highlight(false);
        page.Selected = selected;
        selected?.Highlight(true);
        entry.Bind(selected?.Entry, width);
        entry.SetArt(icons);
    }

    private void ToggleTracking(TechniqueRow row) {
        var tracked = settings[row.Entry].Enabled;
        tracked.Value = !tracked.Value;
        if (!page.TrackedOnly) {
            row.ShowTracking(tracked.Value);
            if (row == page.Selected) entry.RefreshHistory();
            return;
        }

        int index = visible.IndexOf(row);
        Refresh();
        (visible.Count == 0 ? trackedFilter : visible[Math.Min(index, visible.Count - 1)].Track).Select();
    }

    private void TogglePin(Technique item) {
        SelectPin(settings.Pinned is { } pin && pin.Technique == item ? pin : new Selection(item, item.Sequences[0]));
    }

    private void SelectPin(Selection selection) {
        settings.SelectPin(selection);
        var pinned = settings.Pinned?.Technique;
        if (page.PinnedOnly && pinned == null) {
            ApplyFilters();
            pinnedFilter.Select();
            return;
        }
        foreach (var row in visible) row.ShowPin(row.Entry == pinned);
        entry.ShowPins();
    }
}
