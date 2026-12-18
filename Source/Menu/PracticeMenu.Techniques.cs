using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu {
    private Action<TechniqueDefinition>? reviewTechnique;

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
        internal readonly Text Inputs;
        internal readonly InputStrip Glyphs;
        internal float ScrollPosition = 1f;

        internal TechniqueCard(TechniqueDefinition definition, Button button, Text label,
            GameObject selectionMark, RectTransform content, Text inputs, InputStrip glyphs) {
            Definition = definition;
            Button = button;
            Label = label;
            SelectionMark = selectionMark;
            Content = content;
            Inputs = inputs;
            Glyphs = glyphs;
        }
    }

    private sealed class InputStrip {
        internal readonly GameObject Root;
        internal readonly List<InputGlyph> Glyphs = [];
        internal InputStrip(GameObject root) => Root = root;
    }

    private sealed class InputGlyph {
        internal readonly string Token;
        internal readonly GameObject Root;
        internal readonly Image Image;
        internal readonly Text Symbol;

        internal InputGlyph(string token, GameObject root, Image image, Text symbol) {
            Token = token;
            Root = root;
            Image = image;
            Symbol = symbol;
        }
    }

    internal void AttachPerformance(PerformanceView performance) {
        var tab = tabs.Find(candidate => performance.transform.IsChildOf(candidate.Content))
            ?? throw new ArgumentException("The performance view must belong to a menu tab.", nameof(performance));
        reviewTechnique = definition => {
            SelectTab(tab);
            performance.SelectTechnique(definition);
            RebuildNavigation();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(tab.Button.gameObject);
        };
    }

    internal void AddTechniqueCategory(string title, string description, TechniqueCategory category) {
        var content = AddTab(title, description);
        var tab = tabs[tabs.Count - 1];
        var body = CreateFittedBody(content, title);
        var listRoot = CreateRect("Technique browser", body);
        listRoot.anchorMin = Vector2.zero;
        listRoot.anchorMax = Vector2.up;
        listRoot.offsetMin = Vector2.zero;
        listRoot.offsetMax = new Vector2(264f, 0f);
        var search = CreateTechniqueSearch(listRoot, out var clearSearch);
        var list = CreateScrollPane(listRoot, "Techniques", false);
        Stretch((RectTransform)list.transform, top: 58f);
        list.content = CreateVerticalContent(list.viewport, "Technique list", 6f);
        var detail = CreateScrollPane(body, "Technique detail");
        Stretch((RectTransform)detail.transform, 284f);
        var empty = CreateText("No matches", detail.viewport,
            "No matching techniques.\nTry a shorter search or choose Clear.", 20, MenuPalette.Muted);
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
            var heading = CreateText("Technique group", list.content, definition.Group, 17, MenuPalette.Muted);
            heading.fontStyle = FontStyle.Bold;
            heading.alignment = TextAnchor.LowerLeft;
            heading.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
            page.Groups.Add((definition.Group, heading.gameObject));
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
        var background = AddImage(root, Color.white, true);
        var text = CreateText("Search text", root, "", 18, MenuPalette.Text);
        Stretch(text.rectTransform, 12f, 0f, 8f);
        text.alignment = TextAnchor.MiddleLeft;
        var placeholder = CreateText("Search hint", root, "Search techniques", 18, MenuPalette.Muted);
        Stretch(placeholder.rectTransform, 12f, 0f, 8f);
        placeholder.alignment = TextAnchor.MiddleLeft;
        var field = root.gameObject.AddComponent<InputField>();
        field.targetGraphic = background;
        field.textComponent = text;
        field.placeholder = placeholder;
        field.colors = ButtonColors();
        field.characterLimit = 64;
        field.lineType = InputField.LineType.SingleLine;
        RegisterControl(field, root);
        clear = CreateButton(parent, "Clear", out var label);
        label.fontSize = 16;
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
        var button = CreateButton(page.Selector.content, definition.Name, out var label);
        var buttonRect = (RectTransform)button.transform;
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;
        label.fontSize = 18;
        label.alignment = TextAnchor.UpperLeft;
        label.rectTransform.anchorMin = Vector2.up;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(14f, -52f);
        label.rectTransform.offsetMax = new Vector2(-12f, -10f);
        var state = CreateText("Coaching state", buttonRect, "", 16, MenuPalette.Muted);
        state.rectTransform.anchorMin = Vector2.zero;
        state.rectTransform.anchorMax = Vector2.right;
        state.rectTransform.offsetMin = new Vector2(14f, 7f);
        state.rectTransform.offsetMax = new Vector2(-12f, 27f);
        var selectionMark = CreateSelectionMark(buttonRect);
        RegisterControl(button, buttonRect);

        var detail = CreateVerticalContent(page.Detail.viewport, definition.Id, 16f);
        var heading = CreateText("Technique", detail, definition.Name, 28, MenuPalette.Text);
        heading.fontStyle = FontStyle.Bold;
        var inputs = CreateText("Input sequence", detail, "", 20, MenuPalette.Accent);
        var glyphs = CreateInputStrip(detail, definition.InputSequence);
        CreateText("Description", detail, definition.Description, 19, MenuPalette.Text);
        var actions = CreateActionRow(detail);
        AddButton(actions, "Start practice", () => {
            if (!HeroController.UnsafeInstance) {
                footer.text = "Load a save, then start practice.";
                return;
            }
            CoachFeedback.Enabled.Value = true;
            definition.Enabled.Value = true;
            Close();
        });
        AddButton(actions, "Review results", () => reviewTechnique?.Invoke(definition));
        AddToggle(detail, "Coach this technique", "", definition.Enabled);
        if (!string.IsNullOrWhiteSpace(definition.Target)) AddSection(detail, "Aim for", definition.Target);
        if (definition.HasTiming) {
            var timing = AddDisclosure(detail, "Timing settings");
            var range = definition.MarginMs.Description.AcceptableValues as AcceptableValueRange<float>;
            AddSlider(timing, "Practice margin", "Extra time allowed after the target.",
                definition.MarginMs, range?.MinValue ?? 0f, range?.MaxValue ?? 250f, "ms");
            AddButton(timing, "Restore default margin", () => definition.MarginMs.Value = definition.DefaultMarginMs);
        }
        AddTechniqueReference(detail, definition);
        var card = new TechniqueCard(definition, button, label, selectionMark, detail, inputs, glyphs);
        page.Cards.Add(card);
        button.onClick.AddListener(() => SelectTechnique(page, card));
        Bind(definition.Enabled, enabled => {
            state.text = enabled ? "Coaching on" : "Coaching off";
            state.color = enabled ? MenuPalette.Good : MenuPalette.Muted;
        });
        detail.gameObject.SetActive(false);
    }

    private void AddTechniqueReference(RectTransform detail, TechniqueDefinition definition) {
        if (string.IsNullOrWhiteSpace(definition.SourceUrl)) return;
        AddSection(detail, "Reference", definition.SourceLabel);
        var row = CreateActionRow(detail);
        var open = CreateButton(row, "Open reference", out _);
        open.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
        RegisterControl(open, (RectTransform)open.transform);
        var copy = CreateButton(row, "Copy link", out _);
        copy.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;
        RegisterControl(copy, (RectTransform)copy.transform);
        var status = CreateText("Link status", detail, "Opens in your browser.", 17, MenuPalette.Muted);
        open.onClick.AddListener(async () => {
            open.interactable = false;
            status.text = "Requesting browser";
            RebuildNavigation();
            string message = await TechniqueReference.OpenAsync(definition.SourceUrl);
            if (disposed || !status || !open) return;
            status.text = message;
            open.interactable = true;
            LayoutRebuilder.ForceRebuildLayoutImmediate(detail);
            if (IsOpen) RebuildNavigation();
        });
        copy.onClick.AddListener(() => {
            status.text = TechniqueReference.Copy(definition.SourceUrl, value => GUIUtility.systemCopyBuffer = value);
            LayoutRebuilder.ForceRebuildLayoutImmediate(detail);
        });
    }

    private static RectTransform CreateActionRow(RectTransform parent) {
        var row = CreateRect("Actions", parent);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return row;
    }

    private void SelectTechnique(TechniquePage page, TechniqueCard? card) {
        CancelCapture();
        CloseExpandedChoice();
        if (page.Selected != card) {
            if (page.Selected is { } previous) {
                previous.ScrollPosition = page.Detail.verticalNormalizedPosition;
                previous.Content.gameObject.SetActive(false);
                previous.Button.colors = ButtonColors();
                previous.Label.fontStyle = FontStyle.Normal;
                previous.SelectionMark.SetActive(false);
            }
            page.Selected = card;
            page.Detail.content = card?.Content;
            page.Detail.StopMovement();
            if (card == null) return;
            card.Button.colors = ButtonColors(MenuPalette.Selected);
            card.Label.fontStyle = FontStyle.Bold;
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

    private static void RefreshTechniqueInputs(TechniqueCard card) {
        card.Inputs.text = InputLabels.FormatSequence(card.Definition.InputSequence);
        bool anyGlyph = false;
        for (int i = 0; i < card.Glyphs.Glyphs.Count; i++) {
            var glyph = card.Glyphs.Glyphs[i];
            bool available = InputLabels.TryGetGlyph(glyph.Token, out var sprite, out var symbol);
            glyph.Root.SetActive(available);
            if (!available) continue;
            anyGlyph = true;
            glyph.Image.sprite = sprite;
            glyph.Image.color = sprite ? Color.white : MenuPalette.Control;
            glyph.Symbol.text = symbol;
        }
        card.Glyphs.Root.SetActive(anyGlyph);
    }

    private InputStrip CreateInputStrip(RectTransform parent, string sequence) {
        var root = CreateRect("Bound inputs", parent);
        var grid = root.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(80f, 68f);
        grid.spacing = new Vector2(8f, 8f);
        grid.childAlignment = TextAnchor.UpperLeft;
        var strip = new InputStrip(root.gameObject);
        int start = 0;
        while (start < sequence.Length) {
            int open = sequence.IndexOf('{', start);
            if (open < 0) break;
            int close = sequence.IndexOf('}', open + 1);
            if (close < 0) break;
            string token = sequence.Substring(open + 1, close - open - 1);
            if (token == "Move") {
                AddInputGlyph(strip, root, "Left");
                AddInputGlyph(strip, root, "Right");
            } else {
                AddInputGlyph(strip, root, token);
            }
            start = close + 1;
        }
        return strip;
    }

    private void AddInputGlyph(InputStrip strip, RectTransform parent, string token) {
        for (int i = 0; i < strip.Glyphs.Count; i++)
            if (strip.Glyphs[i].Token == token) return;
        var cell = CreateRect(token, parent);
        var graphicRect = CreateRect("Glyph", cell);
        graphicRect.anchorMin = graphicRect.anchorMax = graphicRect.pivot = new Vector2(0.5f, 1f);
        graphicRect.sizeDelta = new Vector2(72f, 40f);
        var graphic = AddImage(graphicRect, Color.white, false);
        graphic.preserveAspect = true;
        var symbol = CreateText("Symbol", graphicRect, "", 18, MenuPalette.Text);
        symbol.alignment = TextAnchor.MiddleCenter;
        Stretch(symbol.rectTransform, 2f, 0f, 2f);
        var label = CreateText("Action", cell, InputLabels.ActionName(token), 17, MenuPalette.Muted);
        label.alignment = TextAnchor.MiddleCenter;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.right;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = new Vector2(0f, 24f);
        strip.Glyphs.Add(new InputGlyph(token, cell.gameObject, graphic, symbol));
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
            card.Button.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = previousCard?.Button ?? (Selectable)page.Search,
                selectOnLeft = page.Tab.Button,
                selectOnRight = firstDetail,
            };
            if (previousCard != null) {
                var links = previousCard.Button.navigation;
                links.selectOnDown = card.Button;
                previousCard.Button.navigation = links;
            }
            previousCard = card;
        }
        if (page.Selected is { } current) {
            for (int i = 0; i < pageControls.Count; i++)
                if (pageControls[i].transform.IsChildOf(current.Content)) focusOrder.Add(pageControls[i]);
        }
        page.Search.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = closeButton,
            selectOnDown = firstVisible?.Button,
            selectOnLeft = page.Tab.Button,
            selectOnRight = page.ClearSearch.interactable ? page.ClearSearch : firstDetail,
        };
        page.ClearSearch.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnUp = closeButton,
            selectOnDown = firstVisible?.Button,
            selectOnLeft = page.Search,
            selectOnRight = firstDetail,
        };
        for (int i = 0; i < tabs.Count; i++) {
            var links = tabs[i].Button.navigation;
            links.selectOnRight = page.Selected?.Button ?? (Selectable)page.Search;
            tabs[i].Button.navigation = links;
        }
        var closeLinks = closeButton.navigation;
        closeLinks.selectOnDown = page.Search;
        closeButton.navigation = closeLinks;
    }

    private RectTransform CreateFittedBody(RectTransform parent, string name) {
        var body = CreateRect(name, parent);
        var size = body.gameObject.AddComponent<LayoutElement>();
        size.preferredHeight = window.sizeDelta.y - 296f;
        fittedBodies.Add(size);
        return body;
    }

    private void LayoutTechniquePanes(TechniquePage page) {
        float contentWidth = window.sizeDelta.x - scrollArea.offsetMin.x + scrollArea.offsetMax.x - 20f;
        float listWidth = Mathf.Clamp(contentWidth * 0.28f, 248f, 292f);
        page.SelectorRect.offsetMax = new Vector2(listWidth, 0f);
        page.DetailRect.offsetMin = new Vector2(listWidth + 18f, 0f);
    }

    private ScrollRect CreateScrollPane(RectTransform parent, string name, bool surface = true) {
        var rect = CreateRect(name, parent);
        AddImage(rect, surface ? MenuPalette.Surface : Color.clear, true);
        var pane = rect.gameObject.AddComponent<ScrollRect>();
        pane.horizontal = false;
        pane.vertical = true;
        pane.movementType = ScrollRect.MovementType.Clamped;
        pane.inertia = false;
        pane.scrollSensitivity = 42f;
        var viewport = CreateRect("Viewport", rect);
        Stretch(viewport, surface ? 20f : 0f, surface ? 18f : 0f, surface ? 24f : 16f, surface ? 18f : 0f);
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
