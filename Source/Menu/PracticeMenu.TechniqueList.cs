using System;
using System.Collections.Generic;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu {
    private const int ListGutter = 16;
    private const int GroupInset = 6;
    private const int LabelInset = 40;
    private const int CoachWidth = 54;
    private const int CoachInset = ListGutter + GroupInset + CoachWidth / 2;

    private sealed class TechniquePage(Tab tab, RectTransform selector, ScrollRect detail,
        InputField search, Button clearSearch, FilterButton all, FilterButton enabled, Text empty) {
        internal readonly Tab Tab = tab;
        internal readonly RectTransform SelectorRect = selector;
        internal readonly RectTransform DetailRect = (RectTransform)detail.transform;
        internal readonly ScrollRect Detail = detail;
        internal readonly InputField Search = search;
        internal readonly Button ClearSearch = clearSearch;
        internal readonly FilterButton All = all;
        internal readonly FilterButton Enabled = enabled;
        internal readonly Text Empty = empty;
        internal readonly List<TechniqueGroup> Groups = [];
        internal TechniqueCard? Selected;
        internal bool EnabledOnly;
        internal float DetailWidth;
    }

    private sealed class FilterButton(Button button, Text label, string title) {
        internal readonly Button Button = button;

        internal void Show(int count, bool active) {
            label.text = $"{title}  {count}";
            label.color = active ? MenuPalette.Accent : MenuPalette.Muted;
            Button.colors = ButtonColors(active ? MenuPalette.Selected : Color.clear);
        }
    }

    private sealed class TechniqueGroup(RectTransform root, Image emblem) {
        internal readonly RectTransform Root = root;
        internal readonly Image Emblem = emblem;
        internal readonly List<TechniqueCard> Cards = [];
    }

    internal void AddTechniqueCategory(string title, TechniqueCategory category) {
        var content = AddTab(title);
        var tab = tabs[tabs.Count - 1];
        var body = CreateFittedBody(content, title);
        var listRoot = CreateRect("Technique browser", body);
        listRoot.anchorMin = Vector2.zero;
        listRoot.anchorMax = Vector2.up;
        listRoot.offsetMin = Vector2.zero;
        var search = CreateTechniqueSearch(listRoot, out var clearSearch);
        var filters = CreateActionRow(listRoot);
        SetHeaderRect(filters, 54, 38, CoachInset + CoachWidth / 2 + 8);
        filters.offsetMin = new Vector2(GroupInset, -92);
        var all = CreateFilter(filters, "All");
        var enabled = CreateFilter(filters, "Enabled");
        var coach = CreateText("Coaching column", listRoot, "Coach", 17, MenuPalette.Accent);
        coach.rectTransform.anchorMin = coach.rectTransform.anchorMax = Vector2.one;
        coach.rectTransform.anchoredPosition = new Vector2(-CoachInset, -73);
        coach.rectTransform.sizeDelta = new Vector2(CoachWidth + 8, 26);
        coach.alignment = TextAnchor.MiddleCenter;

        var list = CreateScrollPane(listRoot, "Techniques", false);
        Stretch((RectTransform)list.transform, top: 102);
        list.content = CreateVerticalContent(list.viewport, "Technique list", 10);
        var detail = CreateScrollPane(body, "Technique detail");
        Stretch((RectTransform)detail.transform);
        var empty = CreateText("No matches", detail.viewport, "", 20, MenuPalette.Muted);
        Stretch(empty.rectTransform, 24, 24, 24, 24);
        empty.alignment = TextAnchor.MiddleCenter;
        empty.gameObject.SetActive(false);
        var page = new TechniquePage(tab, listRoot, detail, search, clearSearch, all, enabled, empty);
        tab.Techniques = page;
        LayoutTechniquePanes(page);

        var byName = new Dictionary<string, TechniqueGroup>(StringComparer.Ordinal);
        foreach (var definition in TechniqueCatalog.All) {
            if (definition.Category != category) continue;
            if (!byName.TryGetValue(definition.Group, out var group)) {
                group = CreateTechniqueGroup(list.content, definition.Group);
                page.Groups.Add(group);
                byName.Add(definition.Group, group);
            }
            AddTechniqueCard(page, group, definition);
        }

        all.Button.onClick.AddListener(() => SetFilter(false));
        enabled.Button.onClick.AddListener(() => SetFilter(true));
        search.onValueChanged.AddListener(_ => FilterTechniques(page));
        clearSearch.onClick.AddListener(() => {
            search.text = "";
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(search.gameObject);
            search.ActivateInputField();
        });

        void SetFilter(bool enabledOnly) {
            if (page.EnabledOnly == enabledOnly) return;
            page.EnabledOnly = enabledOnly;
            FilterTechniques(page);
        }
    }

    private FilterButton CreateFilter(RectTransform parent, string title) {
        var button = CreateButton(parent, title, out var label);
        var size = button.gameObject.AddComponent<LayoutElement>();
        size.preferredHeight = 38;
        size.preferredWidth = 0;
        label.fontSize = label.resizeTextMaxSize = 17;
        RegisterControl(button, (RectTransform)button.transform);
        return new FilterButton(button, label, title);
    }

    private InputField CreateTechniqueSearch(RectTransform parent, out Button clear) {
        var root = CreateRect("Search techniques", parent);
        root.anchorMin = Vector2.up;
        root.anchorMax = Vector2.one;
        root.offsetMin = new Vector2(0, -46);
        root.offsetMax = Vector2.zero;
        var background = JournalArt.Frame(AddImage(root, Color.white, true), art.Button);
        Icon(root, "Search", art.Search, 24, 24);
        var text = CreateText("Search text", root, "", 18, MenuPalette.Text);
        Stretch(text.rectTransform, 46, 0, 46);
        text.alignment = TextAnchor.MiddleLeft;
        var placeholder = CreateText("Search hint", root, "Search techniques", 18, MenuPalette.Muted);
        Stretch(placeholder.rectTransform, 46, 0, 12);
        placeholder.alignment = TextAnchor.MiddleLeft;
        var field = root.gameObject.AddComponent<InputField>();
        field.targetGraphic = background;
        field.textComponent = text;
        field.placeholder = placeholder;
        field.colors = ButtonColors();
        field.characterLimit = 64;
        field.lineType = InputField.LineType.SingleLine;
        RegisterControl(field, root);

        clear = CreateIconButton(parent, "Clear search", art.Close);
        var clearRect = (RectTransform)clear.transform;
        clearRect.anchorMin = clearRect.anchorMax = clearRect.pivot = Vector2.one;
        clearRect.anchoredPosition = Vector2.zero;
        clearRect.sizeDelta = new Vector2(46, 46);
        clear.colors = ButtonColors(Color.clear);
        RegisterControl(clear, clearRect);
        clear.gameObject.SetActive(false);
        return field;
    }

    private TechniqueGroup CreateTechniqueGroup(RectTransform parent, string name) {
        var root = CreateRect(name, parent);
        JournalArt.Frame(AddImage(root, Color.white, false), art.Readout);
        var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(GroupInset, GroupInset, 4, GroupInset);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        var header = CreateRect("Group heading", root);
        header.gameObject.AddComponent<LayoutElement>().preferredHeight = 48;
        var emblem = Icon(header, "Ability", art.Star, 36, 19);
        emblem.useSpriteMesh = true;
        var heading = CreateText("Heading", header, name, 22, MenuPalette.Accent);
        Stretch(heading.rectTransform, LabelInset, 0, 12);
        heading.alignment = TextAnchor.MiddleLeft;
        return new TechniqueGroup(root, emblem);
    }

    private void AddTechniqueCard(TechniquePage page, TechniqueGroup group, TechniqueDefinition definition) {
        var row = CreateRect(definition.Name, group.Root);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        // Let the text set the height of both hit areas when a guide title wraps.
        var button = CreateButton(row, definition.Name, out var label);
        var nameLayout = button.gameObject.AddComponent<HorizontalLayoutGroup>();
        nameLayout.padding = new RectOffset(LabelInset, 36, 6, 6);
        nameLayout.childControlWidth = nameLayout.childControlHeight = true;
        nameLayout.childForceExpandWidth = nameLayout.childForceExpandHeight = true;
        var nameSize = button.gameObject.AddComponent<LayoutElement>();
        nameSize.preferredWidth = 0;
        nameSize.flexibleWidth = 1;
        nameSize.minHeight = 46;
        label.resizeTextForBestFit = false;
        label.fontSize = 19;
        label.alignment = TextAnchor.MiddleLeft;
        // Keep the last phrase of the combined Pogo / Clawline title together.
        if (definition.Id == "pogo-dash-through")
            label.text = definition.Name.Replace(" through ", "\nthrough ");
        var selectionMark = CreateSelectionMark(label, gap: 18);
        RegisterControl(button, row);

        var rect = CreateRect("Coach " + definition.Name, row);
        var toggle = CreateButtonBase(rect);
        var toggleSize = rect.gameObject.AddComponent<LayoutElement>();
        toggleSize.minWidth = toggleSize.preferredWidth = CoachWidth;
        var indicator = Icon(rect, "Check", art.Empty, 30);
        toggle.colors = ButtonColors(Color.clear);
        RegisterControl(toggle, row);

        var detail = CreateVerticalContent(page.Detail.viewport, definition.Id, 14);
        detail.gameObject.SetActive(false);
        var card = new TechniqueCard(definition, row, button, label, selectionMark, detail, toggle);
        group.Cards.Add(card);
        button.onClick.AddListener(() => {
            if (page.Selected == card) return;
            SelectTechnique(page, card);
            RebuildNavigation();
        });
        toggle.onClick.AddListener(() => definition.Enabled.Value = !definition.Enabled.Value);
        Bind(definition.Enabled, enabled => {
            indicator.sprite = enabled ? art.Checked : art.Empty;
            indicator.color = enabled ? MenuPalette.Good : MenuPalette.Muted;
            indicator.rectTransform.sizeDelta = Vector2.one * (enabled ? 32 : 24);
            StyleTechnique(card, page.Selected == card);
            if (IsOpen && selectedTab == page.Tab) FilterTechniques(page, card);
        });
    }

    private static void StyleTechnique(TechniqueCard card, bool selected) {
        card.Button.colors = ButtonColors(selected ? MenuPalette.Selected : Color.clear);
        card.Label.color = selected ? MenuPalette.Accent
            : card.Definition.Enabled.Value ? MenuPalette.Text : MenuPalette.Muted;
        card.SelectionMark.SetActive(selected);
    }

    private void RefreshTechniquePage(TechniquePage page) {
        var previous = page.Selected;
        RefreshGroupEmblems(page);
        FilterTechniques(page);
        if (previous != null && page.Selected == previous) RefreshTechniqueInputs(previous);
    }

    private void RefreshTechniqueArt() {
        if (!IsOpen || selectedTab?.Techniques is not { } page) return;
        RefreshGroupEmblems(page);
        if (page.Selected is { } card)
            card.Emblem.sprite = art.Techniques.Get(card.Definition) ?? art.Wings;
    }

    private void RefreshGroupEmblems(TechniquePage page) {
        foreach (var group in page.Groups) {
            var sprite = art.Techniques.Get(group.Cards[0].Definition);
            group.Emblem.sprite = sprite ? sprite : art.Star;
            group.Emblem.rectTransform.sizeDelta = Vector2.one * (sprite ? 36 : 20);
            group.Emblem.color = sprite ? MenuPalette.Text : MenuPalette.Accent;
        }
    }

    private void FilterTechniques(TechniquePage page, TechniqueCard? changed = null) {
        var filter = new TechniqueFilter(page.Search.text, page.EnabledOnly);
        page.ClearSearch.gameObject.SetActive(page.Search.text.Length > 0);
        TechniqueCard? first = null;
        TechniqueCard? firstEnabled = null;
        TechniqueCard? before = null;
        TechniqueCard? after = null;
        bool passedChange = false;
        foreach (var group in page.Groups) {
            int start = filter.Visible;
            foreach (var card in group.Cards) {
                var drill = card.Definition;
                bool visible = filter.Include(drill.Name, drill.OriginalName, drill.Group, drill.Description, drill.Enabled.Value);
                card.Row.gameObject.SetActive(visible);
                if (card == changed) passedChange = true;
                if (!visible) continue;
                first ??= card;
                if (drill.Enabled.Value) firstEnabled ??= card;
                if (passedChange) after ??= card;
                else before = card;
            }
            group.Root.gameObject.SetActive(filter.Visible > start);
        }

        page.All.Show(filter.All, !page.EnabledOnly);
        page.Enabled.Show(filter.Enabled, page.EnabledOnly);
        page.Empty.gameObject.SetActive(first == null);
        if (first == null) {
            page.Empty.text = page.EnabledOnly && filter.All > 0
                ? "No enabled techniques here.\nChoose All to see the other drills."
                : "No matches.\nTry a shorter search.";
        }

        // Removing a check in Enabled can hide the focused control during its own click.
        bool removed = changed != null && !changed.Row.gameObject.activeSelf;
        if (changed != null && !page.EnabledOnly) return;
        var neighbour = after ?? before;
        if (page.Selected == null || !page.Selected.Row.gameObject.activeSelf)
            SelectTechnique(page, removed ? neighbour : firstEnabled ?? first);

        RebuildNavigation();
        if (removed && EventSystem.current) {
            var focus = neighbour?.Switch ?? page.All.Button;
            EventSystem.current.SetSelectedGameObject(focus.gameObject);
        } else if (page.Selected is { } selected) {
            selected.Focus.Reveal();
        }
    }

    private void ConfigureTechniqueNavigation(TechniquePage page) {
        focusOrder.Clear();
        focusOrder.Add(coachingButton);
        focusOrder.Add(closeButton);
        for (int i = 0; i < tabs.Count; i++) focusOrder.Add(tabs[i].Button);
        focusOrder.Add(page.Search);
        bool canClear = page.ClearSearch.gameObject.activeSelf;
        if (canClear) focusOrder.Add(page.ClearSearch);
        var all = page.All.Button;
        var enabled = page.Enabled.Button;
        focusOrder.Add(all);
        focusOrder.Add(enabled);
        var currentFilter = page.EnabledOnly ? enabled : all;
        TechniqueCard? firstVisible = null;
        TechniqueCard? previousCard = null;
        Selectable? firstDetail = null;
        Selectable? previousDetail = null;
        if (page.Selected is { } selected) {
            for (int i = 0; i < pageControls.Count; i++) {
                var control = pageControls[i];
                if (!control.transform.IsChildOf(selected.Content)) continue;
                firstDetail ??= control;
                control.navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = previousDetail ?? selected.Button,
                    selectOnLeft = control is Slider ? null : selected.Button,
                };
                if (previousDetail) {
                    var links = previousDetail!.navigation;
                    links.selectOnDown = control;
                    previousDetail.navigation = links;
                }
                previousDetail = control;
            }
        }
        foreach (var group in page.Groups) {
            if (!group.Root.gameObject.activeSelf) continue;
            foreach (var card in group.Cards) {
                if (!card.Row.gameObject.activeSelf) continue;
                firstVisible ??= card;
                focusOrder.Add(card.Button);
                focusOrder.Add(card.Switch);
                card.Switch.navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnLeft = card.Button,
                    selectOnUp = previousCard?.Switch ?? currentFilter,
                    selectOnRight = firstDetail,
                };
                card.Button.navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = previousCard?.Button ?? currentFilter,
                    selectOnLeft = page.Tab.Button,
                    selectOnRight = card.Switch,
                };
                if (previousCard != null) {
                    var links = previousCard.Button.navigation;
                    links.selectOnDown = card.Button;
                    previousCard.Button.navigation = links;
                    links = previousCard.Switch.navigation;
                    links.selectOnDown = card.Switch;
                    previousCard.Switch.navigation = links;
                }
                previousCard = card;
            }
        }
        if (page.Selected is { } current) {
            for (int i = 0; i < pageControls.Count; i++)
                if (pageControls[i].transform.IsChildOf(current.Content)) focusOrder.Add(pageControls[i]);
        }
        all.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = page.Search,
            selectOnLeft = page.Tab.Button,
            selectOnRight = enabled,
            selectOnDown = firstVisible?.Button,
        };
        enabled.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = page.Search,
            selectOnLeft = all,
            selectOnRight = firstDetail,
            selectOnDown = firstVisible?.Button,
        };
        page.Search.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = page.Tab.Button,
            selectOnDown = currentFilter,
            selectOnLeft = page.Tab.Button,
            selectOnRight = canClear ? page.ClearSearch : firstDetail,
        };
        page.ClearSearch.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = page.Tab.Button,
            selectOnDown = currentFilter,
            selectOnLeft = page.Search,
            selectOnRight = firstDetail,
        };
        for (int i = 0; i < tabs.Count; i++) {
            var links = tabs[i].Button.navigation;
            links.selectOnDown = page.Search;
            tabs[i].Button.navigation = links;
        }
        var closeLinks = closeButton.navigation;
        closeLinks.selectOnDown = page.Search;
        closeButton.navigation = closeLinks;
    }
}
