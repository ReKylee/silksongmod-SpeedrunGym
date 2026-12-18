using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu {
    private const int LabelInset = 34;
    private const int ListGutter = 16;
    private const int CoachWidth = 60;
    private const int CoachInset = ListGutter + 4 + CoachWidth / 2;
    private const int LabelRight = CoachWidth + 34;

    private PerformanceView? performance;
    private Tab? resultsTab;

    private sealed class TechniquePage {
        internal readonly Tab Tab;
        internal readonly ScrollRect Selector;
        internal readonly ScrollRect Detail;
        internal readonly RectTransform SelectorRect;
        internal readonly RectTransform DetailRect;
        internal readonly InputField Search;
        internal readonly Button ClearSearch;
        internal readonly Text Empty;
        internal readonly List<TechniqueCard> Cards = [];
        internal readonly List<(string Name, GameObject Heading)> Groups = [];
        internal TechniqueCard? Selected;
        internal float DetailWidth;

        internal TechniquePage(Tab tab, RectTransform selectorRoot, ScrollRect list, ScrollRect detail,
            InputField search, Button clearSearch, Text empty) {
            Tab = tab;
            SelectorRect = selectorRoot;
            Selector = list;
            Detail = detail;
            DetailRect = (RectTransform)detail.transform;
            Search = search;
            ClearSearch = clearSearch;
            Empty = empty;
        }
    }

    private sealed class TechniqueCard {
        internal readonly TechniqueDefinition Definition;
        internal readonly Button Button;
        internal readonly Text Label;
        internal readonly GameObject SelectionMark;
        internal readonly RectTransform Content;
        internal readonly Button Switch;
        internal Image Emblem = null!;
        internal InputStrip? Glyphs;
        internal ResultCard LastResult = null!;
        internal LayoutElement ResultSize = null!;
        internal Text? NeedleTrace;
        internal float ScrollPosition = 1f;

        internal TechniqueCard(TechniqueDefinition definition, Button button, Text label,
            GameObject selectionMark, RectTransform content, Button toggle) {
            Definition = definition;
            Button = button;
            Label = label;
            SelectionMark = selectionMark;
            Content = content;
            Switch = toggle;
        }
    }

    private sealed class InputStrip {
        internal readonly List<InputGlyph> Glyphs = [];
    }

    private sealed class InputGlyph {
        internal readonly string Token;
        internal readonly Image Image;
        internal readonly Text Symbol;

        internal InputGlyph(string token, Image image, Text symbol) {
            Token = token;
            Image = image;
            Symbol = symbol;
        }
    }

    internal void AttachPerformance(PerformanceView performance) {
        var tab = tabs.Find(candidate => performance.transform.IsChildOf(candidate.Content))
            ?? throw new ArgumentException("The performance view must belong to a menu tab.", nameof(performance));
        this.performance = performance;
        resultsTab = tab;
    }

    internal void AddTechniqueCategory(string title, TechniqueCategory category) {
        var content = AddTab(title);
        var tab = tabs[tabs.Count - 1];
        var body = CreateFittedBody(content, title);
        var listRoot = CreateRect("Technique browser", body);
        listRoot.anchorMin = Vector2.zero;
        listRoot.anchorMax = Vector2.up;
        listRoot.offsetMin = Vector2.zero;
        listRoot.offsetMax = new Vector2(264f, 0f);
        var search = CreateTechniqueSearch(listRoot, out var clearSearch);
        var list = CreateScrollPane(listRoot, "Techniques", false);
        var legend = CreateText("List labels", listRoot, "Technique", 17, MenuPalette.Muted);
        SetHeaderRect(legend.rectTransform, 56, 26, LabelRight);
        legend.rectTransform.offsetMin = new Vector2(LabelInset, -82);
        legend.alignment = TextAnchor.MiddleLeft;
        var coach = CreateText("Coaching column", listRoot, "Coach", 17, MenuPalette.Accent);
        coach.rectTransform.anchorMin = coach.rectTransform.anchorMax = Vector2.one;
        coach.rectTransform.anchoredPosition = new Vector2(-CoachInset, -69);
        coach.rectTransform.sizeDelta = new Vector2(CoachWidth, 26);
        coach.alignment = TextAnchor.MiddleCenter;
        Stretch((RectTransform)list.transform, top: 90f);
        list.content = CreateVerticalContent(list.viewport, "Technique list", 6f);
        var detail = CreateScrollPane(body, "Technique detail");
        Stretch((RectTransform)detail.transform, 284f);
        var empty = CreateText("No matches", detail.viewport,
            "No matching techniques.\nTry a shorter search.", 20, MenuPalette.Muted);
        Stretch(empty.rectTransform, 24f, 24f, 24f, 24f);
        empty.alignment = TextAnchor.MiddleCenter;
        empty.gameObject.SetActive(false);
        var page = new TechniquePage(tab, listRoot, list, detail, search, clearSearch, empty);
        tab.Techniques = page;
        LayoutTechniquePanes(page);

        var groups = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < TechniqueCatalog.All.Count; i++) {
            var definition = TechniqueCatalog.All[i];
            if (definition.Category != category || !groups.Add(definition.Group)) continue;
            var group = CreateRect("Technique group", list.content);
            group.gameObject.AddComponent<LayoutElement>().preferredHeight = 36;
            var heading = CreateText("Heading", group, definition.Group, 18, MenuPalette.Text);
            Stretch(heading.rectTransform, LabelInset, 0, LabelRight);
            heading.fontStyle = FontStyle.Bold;
            heading.alignment = TextAnchor.LowerLeft;
            page.Groups.Add((definition.Group, group.gameObject));
            for (int j = 0; j < TechniqueCatalog.All.Count; j++) {
                var candidate = TechniqueCatalog.All[j];
                if (candidate.Category == category && candidate.Group == definition.Group)
                    AddTechniqueCard(page, candidate);
            }
        }
        search.onValueChanged.AddListener(_ => FilterTechniques(page));
        clearSearch.onClick.AddListener(() => {
            search.text = "";
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(search.gameObject);
            search.ActivateInputField();
        });
        if (page.Cards.Count == 0) return;
        var initial = page.Cards[0];
        for (int i = 0; i < page.Cards.Count; i++) {
            if (!page.Cards[i].Definition.Enabled.Value) continue;
            initial = page.Cards[i];
            break;
        }
        SelectTechnique(page, initial);
    }

    private InputField CreateTechniqueSearch(RectTransform parent, out Button clear) {
        var root = CreateRect("Search techniques", parent);
        root.anchorMin = Vector2.up;
        root.anchorMax = Vector2.one;
        root.offsetMin = new Vector2(0f, -44f);
        root.offsetMax = new Vector2(-62f, 0f);
        var background = JournalArt.Frame(AddImage(root, Color.white, true), art.Button);
        Icon(root, "Search", art.Search, 24, 22);
        var text = CreateText("Search text", root, "", 18, MenuPalette.Text);
        Stretch(text.rectTransform, 40, 0, 10);
        text.alignment = TextAnchor.MiddleLeft;
        var placeholder = CreateText("Search hint", root, "Search techniques", 18, MenuPalette.Muted);
        Stretch(placeholder.rectTransform, 40, 0, 10);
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
        clearRect.sizeDelta = new Vector2(56f, 44f);
        clear.interactable = false;
        RegisterControl(clear, clearRect);
        return field;
    }

    private void FilterTechniques(TechniquePage page) {
        string[] terms = page.Search.text.Split([' ', '\t', '\n'], StringSplitOptions.RemoveEmptyEntries);
        page.ClearSearch.interactable = page.Search.text.Length > 0;
        TechniqueCard? first = null;
        for (int i = 0; i < page.Cards.Count; i++) {
            var card = page.Cards[i];
            bool visible = true;
            for (int j = 0; j < terms.Length; j++) {
                string term = terms[j];
                if (card.Definition.Name.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || card.Definition.OriginalName.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || card.Definition.Group.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0
                    || card.Definition.Description.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0) continue;
                visible = false;
                break;
            }
            card.Button.gameObject.SetActive(visible);
            if (visible) first ??= card;
        }
        for (int i = 0; i < page.Groups.Count; i++) {
            var group = page.Groups[i];
            bool visible = false;
            for (int j = 0; j < page.Cards.Count; j++) {
                var card = page.Cards[j];
                if (card.Definition.Group != group.Name || !card.Button.gameObject.activeSelf) continue;
                visible = true;
                break;
            }
            group.Heading.SetActive(visible);
        }
        if (page.Selected is not { } selected || !selected.Button.gameObject.activeSelf)
            SelectTechnique(page, first);
        page.Empty.gameObject.SetActive(first == null);
        LayoutRebuilder.ForceRebuildLayoutImmediate(page.Selector.content);
        page.Selector.verticalNormalizedPosition = 1f;
        if (IsOpen) RebuildNavigation();
    }

    private void AddTechniqueCard(TechniquePage page, TechniqueDefinition definition) {
        var button = CreateMenuItem(page.Selector.content, definition.Name, out var label);
        var buttonRect = (RectTransform)button.transform;
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
        label.alignment = TextAnchor.MiddleLeft;
        Stretch(label.rectTransform, LabelInset, 0, LabelRight);
        var selectionMark = CreateSelectionMark(label);
        RegisterControl(button, buttonRect);
        var rect = CreateRect("Coach " + definition.Name, buttonRect);
        var toggle = CreateButtonBase(rect);
        var indicator = Icon(rect, "Check", art.Empty, 32);
        toggle.colors = ButtonColors(Color.clear);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1, .5f);
        rect.sizeDelta = new Vector2(CoachWidth, 48);
        rect.anchoredPosition = new Vector2(-4, 0);
        RegisterControl(toggle, buttonRect);
        toggle.onClick.AddListener(() => definition.Enabled.Value = !definition.Enabled.Value);
        Bind(definition.Enabled, enabled => {
            indicator.sprite = enabled ? art.Checked : art.Empty;
            indicator.color = enabled ? MenuPalette.Good : MenuPalette.Muted;
        });

        var detail = CreateVerticalContent(page.Detail.viewport, definition.Id, 14f);
        detail.gameObject.SetActive(false);
        var card = new TechniqueCard(definition, button, label, selectionMark, detail, toggle);
        page.Cards.Add(card);
        button.onClick.AddListener(() => SelectTechnique(page, card));
    }

    private void BuildDetail(TechniqueCard card) {
        var definition = card.Definition;
        var detail = card.Content;
        var header = CreateActionRow(detail);
        var headerLayout = header.GetComponent<HorizontalLayoutGroup>();
        headerLayout.childForceExpandWidth = false;
        headerLayout.spacing = 24;
        var emblem = CreateRect("Ability", header);
        var bounds = emblem.gameObject.AddComponent<LayoutElement>();
        bounds.minWidth = bounds.preferredWidth = 150;
        bounds.preferredHeight = 112;
        card.Emblem = AddImage(emblem, Color.white, false);
        card.Emblem.preserveAspect = true;
        card.Emblem.useSpriteMesh = true;
        var heading = CreateText("Technique", header, definition.Name, 34, MenuPalette.Text);
        heading.alignment = TextAnchor.MiddleLeft;
        card.Glyphs = CreateInputStrip(detail, definition.InputSequence);
        var description = CreateText("Description", detail, definition.Description, 21, MenuPalette.Text);
        description.alignment = TextAnchor.MiddleCenter;
        card.LastResult = new ResultCard(CreateRect("Last attempt", detail), font, art);
        card.ResultSize = card.LastResult.Rect.gameObject.AddComponent<LayoutElement>();
        if (definition.Id == "needle-reset") {
            card.NeedleTrace = CreateText("Last sequence", detail, "", 18, MenuPalette.Accent);
            card.NeedleTrace.alignment = TextAnchor.MiddleCenter;
        }
        if (definition.HasTiming) {
            var timing = CreateActionRow(detail);
            var controlsHost = CreateRect("Timing", timing);
            var layout = controlsHost.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            controlsHost.gameObject.AddComponent<LayoutElement>().preferredWidth = 450;
            var range = (AcceptableValueRange<float>)definition.MarginMs.Description.AcceptableValues;
            AddSlider(controlsHost, "Timing margin", "", definition.MarginMs, range.MinValue, range.MaxValue, "ms");
            var reset = AddButton(timing, "Default", () => definition.MarginMs.Value = definition.DefaultMarginMs, icon: art.Reset);
            reset.GetComponent<LayoutElement>().preferredWidth = 136;
            timing.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        }
        AddTechniqueReference(detail, definition);
    }

    private void AddTechniqueReference(RectTransform detail, TechniqueDefinition definition) {
        var row = CreateActionRow(detail);
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        var status = CreateText("Link status", detail, "", 16, MenuPalette.Muted);
        status.alignment = TextAnchor.MiddleCenter;
        status.gameObject.SetActive(false);
        void ShowStatus(string message) {
            if (disposed || !status) return;
            status.text = message;
            status.gameObject.SetActive(message.Length > 0);
        }
        void Link(string title, string url, Sprite icon) {
            AddButton(row, title, async () => {
                string result = await TechniqueReference.OpenAsync(url);
                ShowStatus(result);
            }, icon: icon);
        }
        Link("Guide", definition.SourceUrl, art.Book);
        if (definition.Example is { } example)
            Link(definition.Id == "needle-reset" ? "Watch air" : "Watch", example, art.Play);
        if (definition.Id == "needle-reset")
            Link("Watch low jump", TechniqueDefinition.CombatClip + "nail-jump-dash-slow.gif", art.Play);
        AddButton(row, "Copy link", () => ShowStatus(TechniqueReference.Copy(definition.SourceUrl,
            value => GUIUtility.systemCopyBuffer = value)), icon: art.Copy);
    }

    internal RectTransform CreateActionRow(RectTransform parent) {
        var row = CreateRect("Actions", parent);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.MiddleCenter;
        return row;
    }

    private void SelectTechnique(TechniquePage page, TechniqueCard? card) {
        CancelCapture();
        CloseExpandedChoice();
        if (page.Selected != card) {
            if (page.Selected is { } previous) {
                previous.ScrollPosition = page.Detail.verticalNormalizedPosition;
                previous.Content.gameObject.SetActive(false);
                previous.Button.colors = ButtonColors(MenuPalette.Muted);
                previous.Label.fontStyle = FontStyle.Normal;
                previous.SelectionMark.SetActive(false);
            }
            page.Selected = card;
            page.Detail.content = card?.Content;
            page.Detail.StopMovement();
            if (card == null) return;
            if (card.Glyphs == null) BuildDetail(card);
            card.Button.colors = ButtonColors(MenuPalette.Accent);
            card.Label.fontStyle = FontStyle.Bold;
            FitTechniqueCursors(page, card);
            card.SelectionMark.SetActive(true);
            card.Content.gameObject.SetActive(true);
        }
        if (card == null) return;
        RefreshTechniqueInputs(card);
        LayoutRebuilder.ForceRebuildLayoutImmediate(card.Content);
        page.Detail.verticalNormalizedPosition = card.ScrollPosition;
        if (IsOpen && selectedTab == page.Tab) RebuildNavigation();
    }

    private void RefreshTechniqueInputs() {
        if (selectedTab?.Techniques?.Selected is { } card) RefreshTechniqueInputs(card);
    }

    private void RefreshEmblem() {
        if (IsOpen && selectedTab?.Techniques?.Selected is { } card)
            card.Emblem.sprite = art.Techniques.Get(card.Definition) ?? art.Wings;
    }

    private void RefreshTechniqueInputs(TechniqueCard card) {
        if (card.Glyphs == null) return;
        if (IsOpen && selectedTab?.Techniques is { } page && page.Selected == card) {
            RefreshEmblem();
            RefreshLastAttempt(page, card);
        }
        for (int i = 0; i < card.Glyphs.Glyphs.Count; i++) {
            var glyph = card.Glyphs.Glyphs[i];
            bool available = InputLabels.TryGetGlyph(glyph.Token, out var sprite, out var symbol);
            if (!available) symbol = InputLabels.Binding(InputHandler.UnsafeInstance, glyph.Token);
            glyph.Image.sprite = sprite ? sprite : art.Button;
            glyph.Image.type = sprite ? Image.Type.Simple : Image.Type.Sliced;
            glyph.Symbol.text = symbol;
        }
    }

    private static void RefreshLastAttempt(TechniquePage page, TechniqueCard card) {
        var history = card.Definition.History;
        card.ResultSize.preferredHeight = card.LastResult.ShowLatest(page.DetailWidth, history);
        if (card.NeedleTrace is { } trace) {
            trace.text = TechniqueCoach.NeedleTrace;
            trace.gameObject.SetActive(history.Count == 0 && trace.text.Length > 0);
        }
    }

    private InputStrip CreateInputStrip(RectTransform parent, string sequence) {
        var root = CreateRect("Bound inputs", parent);
        JournalArt.Frame(AddImage(root, Color.white, false), art.Readout);
        var layout = root.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 16, 10);
        layout.spacing = 8;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandHeight = false;
        var strip = new InputStrip();
        foreach (string variant in sequence.Split('\n')) {
            int colon = variant.IndexOf(':');
            if (colon >= 0 && !variant.Substring(0, colon).Contains("{")) {
                var name = CreateText("Variation", root, variant.Substring(0, colon), 17, MenuPalette.Accent);
                name.alignment = TextAnchor.MiddleCenter;
            } else colon = -1;
            var steps = variant.Substring(colon + 1).Split('>');
            var row = CreateActionRow(root);
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 90;
            var flow = row.GetComponent<HorizontalLayoutGroup>();
            flow.childAlignment = TextAnchor.UpperCenter;
            flow.spacing = 2;
            flow.childForceExpandWidth = false;
            for (int i = 0; i < steps.Length; i++) {
                if (i > 0) {
                    var arrow = AddImage(CreateRect("Then", row), MenuPalette.Accent, false);
                    arrow.sprite = art.Next;
                    arrow.preserveAspect = true;
                    var size = arrow.gameObject.AddComponent<LayoutElement>();
                    size.preferredWidth = 20;
                    size.preferredHeight = 44;
                }
                var chord = steps[i].Split('+');
                for (int j = 0; j < chord.Length; j++) {
                    if (j > 0) AddChordSign(row);
                    AddStep(strip, row, chord[j].Trim());
                }
            }
        }
        return strip;
    }

    private void AddChordSign(RectTransform row) {
        var separator = CreateText("Sequence", row, "+", 20, MenuPalette.Accent);
        separator.alignment = TextAnchor.MiddleCenter;
        var size = separator.gameObject.AddComponent<LayoutElement>();
        size.preferredWidth = 20;
        size.preferredHeight = 44;
    }

    private void AddStep(InputStrip strip, RectTransform row, string step) {
        var cell = CreateRect("Input", row);
        var size = cell.gameObject.AddComponent<LayoutElement>();
        size.minWidth = 48;
        size.preferredWidth = 116;
        size.preferredHeight = 90;
        int start = step.IndexOf('{');
        int end = step.IndexOf('}');
        bool keyed = start >= 0 && end > start;
        string token = keyed ? step.Substring(start + 1, end - start - 1) : "";
        var label = CreateText("Action", cell, keyed ? step.Replace("{" + token + "}", InputLabels.ActionName(token)) : step,
            17, keyed ? MenuPalette.Text : MenuPalette.Accent);
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 13;
        label.resizeTextMaxSize = 17;
        Stretch(label.rectTransform, bottom: keyed ? 0 : 46, top: keyed ? 46 : 0);
        if (!keyed) return;
        if (token == "Move") {
            Glyph("Left", 0, .5f);
            Glyph("Right", .5f, 1);
        } else Glyph(token, 0, 1);

        void Glyph(string action, float left, float right) {
            var graphic = CreateRect(action, cell);
            graphic.anchorMin = new Vector2(left, 1);
            graphic.anchorMax = new Vector2(right, 1);
            graphic.offsetMin = new Vector2(2, -44);
            graphic.offsetMax = new Vector2(-2, 0);
            var icon = AddImage(graphic, Color.white, false);
            icon.preserveAspect = true;
            var symbol = CreateText("Binding", graphic, "", 19, MenuPalette.Text);
            symbol.alignment = TextAnchor.MiddleCenter;
            symbol.resizeTextForBestFit = true;
            symbol.resizeTextMinSize = 11;
            symbol.resizeTextMaxSize = 19;
            Stretch(symbol.rectTransform, 2, 0, 2);
            strip.Glyphs.Add(new InputGlyph(action, icon, symbol));
        }
    }

    private void ConfigureTechniqueNavigation(TechniquePage page) {
        focusOrder.Clear();
        focusOrder.Add(coachingButton);
        focusOrder.Add(closeButton);
        for (int i = 0; i < tabs.Count; i++) focusOrder.Add(tabs[i].Button);
        focusOrder.Add(page.Search);
        if (page.ClearSearch.interactable) focusOrder.Add(page.ClearSearch);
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
        for (int i = 0; i < page.Cards.Count; i++) {
            var card = page.Cards[i];
            if (!card.Button.gameObject.activeSelf) continue;
            firstVisible ??= card;
            focusOrder.Add(card.Button);
            focusOrder.Add(card.Switch);
            card.Switch.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = card.Button,
                selectOnUp = previousCard?.Switch ?? (Selectable)page.Search,
                selectOnRight = firstDetail,
            };
            card.Button.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = previousCard?.Button ?? (Selectable)page.Search,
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
        if (page.Selected is { } current) {
            for (int i = 0; i < pageControls.Count; i++)
                if (pageControls[i].transform.IsChildOf(current.Content)) focusOrder.Add(pageControls[i]);
        }
        page.Search.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = page.Tab.Button,
            selectOnDown = firstVisible?.Button,
            selectOnLeft = page.Tab.Button,
            selectOnRight = page.ClearSearch.interactable ? page.ClearSearch : firstDetail,
        };
        page.ClearSearch.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = page.Tab.Button,
            selectOnDown = firstVisible?.Button,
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

    private RectTransform CreateFittedBody(RectTransform parent, string name) {
        var body = CreateRect(name, parent);
        var size = body.gameObject.AddComponent<LayoutElement>();
        size.preferredHeight = window.sizeDelta.y - 254f;
        fittedBodies.Add(size);
        return body;
    }

    private void LayoutTechniquePanes(TechniquePage page) {
        float contentWidth = window.sizeDelta.x - scrollArea.offsetMin.x + scrollArea.offsetMax.x - 20f;
        float listWidth = Mathf.Clamp(contentWidth * 0.32f, 340f, 460f);
        page.SelectorRect.offsetMax = new Vector2(listWidth, 0f);
        page.DetailRect.offsetMin = new Vector2(listWidth + 18f, 0f);
        page.DetailWidth = contentWidth - page.DetailRect.offsetMin.x - 56f;
        if (page.Selected is { } card) {
            FitTechniqueCursors(page, card);
            if (IsOpen && selectedTab == page.Tab) RefreshLastAttempt(page, card);
        }
    }

    private static void FitTechniqueCursors(TechniquePage page, TechniqueCard card) {
        var mark = (RectTransform)card.SelectionMark.transform;
        float available = page.SelectorRect.sizeDelta.x - ListGutter - LabelInset - LabelRight;
        mark.anchorMin = Vector2.zero;
        mark.anchorMax = Vector2.up;
        mark.pivot = new Vector2(0, .5f);
        mark.sizeDelta = new Vector2(Mathf.Min(available, Mathf.Ceil(card.Label.preferredWidth)), 0);
        mark.anchoredPosition = Vector2.zero;
    }

    private ScrollRect CreateScrollPane(RectTransform parent, string name, bool surface = true) {
        var rect = CreateRect(name, parent);
        var background = AddImage(rect, surface ? Color.white : Color.clear, true);
        if (surface) JournalArt.Frame(background, art.Panel);
        var pane = rect.gameObject.AddComponent<ScrollRect>();
        pane.horizontal = false;
        pane.vertical = true;
        pane.movementType = ScrollRect.MovementType.Clamped;
        pane.inertia = false;
        pane.scrollSensitivity = 42f;
        var viewport = CreateRect("Viewport", rect);
        Stretch(viewport, surface ? 28 : 0, surface ? 24 : 0, surface ? 28 : ListGutter, surface ? 24 : 0);
        AddImage(viewport, Color.clear, true);
        viewport.gameObject.AddComponent<RectMask2D>();
        pane.viewport = viewport;
        CreateScrollbar(pane);
        return pane;
    }

    private static RectTransform CreateVerticalContent(RectTransform parent, string name, float spacing) {
        var content = CreateRect(name, parent);
        content.anchorMin = content.pivot = Vector2.up;
        content.anchorMax = Vector2.one;
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return content;
    }
}
