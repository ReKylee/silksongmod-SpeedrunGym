using System.Collections.Generic;
using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu {
    private sealed class TechniquePage {
        internal readonly Tab Tab;
        internal readonly ScrollRect Selector;
        internal readonly ScrollRect Detail;
        internal readonly RectTransform SelectorRect;
        internal readonly RectTransform DetailRect;
        internal readonly List<TechniqueCard> Cards = [];
        internal TechniqueCard? Selected;

        internal TechniquePage(Tab tab, ScrollRect list, ScrollRect detail) {
            Tab = tab;
            Selector = list;
            Detail = detail;
            SelectorRect = (RectTransform)list.transform;
            DetailRect = (RectTransform)detail.transform;
        }
    }

    private sealed class TechniqueCard {
        internal readonly TechniqueDefinition Definition;
        internal readonly Button Button;
        internal readonly Text Label;
        internal readonly RectTransform Content;
        internal readonly Text Inputs;
        internal readonly InputStrip Glyphs;
        internal float ScrollPosition = 1f;

        internal TechniqueCard(TechniqueDefinition definition, Button button, Text label,
            RectTransform content, Text inputs, InputStrip glyphs) {
            Definition = definition;
            Button = button;
            Label = label;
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

    internal void AddTechniqueCategory(string title, string description, TechniqueCategory category) {
        var content = AddTab(title, description);
        var tab = tabs[tabs.Count - 1];
        var body = CreateFittedBody(content, title);
        var list = CreateScrollPane(body, "Techniques");
        var listRect = (RectTransform)list.transform;
        listRect.anchorMin = Vector2.zero;
        listRect.anchorMax = Vector2.up;
        listRect.offsetMin = Vector2.zero;
        listRect.offsetMax = new Vector2(264f, 0f);
        list.content = CreateVerticalContent(list.viewport, "TechniqueList", 6f);

        var detail = CreateScrollPane(body, "TechniqueDetail");
        Stretch((RectTransform)detail.transform, 284f);
        var page = new TechniquePage(tab, list, detail);
        tab.Techniques = page;
        LayoutTechniquePanes(page);

        for (int i = 0; i < TechniqueCatalog.All.Count; i++) {
            var definition = TechniqueCatalog.All[i];
            if (definition.Category != category) continue;
            AddTechniqueCard(page, definition);
        }
        if (page.Cards.Count == 0) return;
        var initial = page.Cards[0];
        for (int i = 0; i < page.Cards.Count; i++) {
            if (!page.Cards[i].Definition.Enabled.Value) continue;
            initial = page.Cards[i];
            break;
        }
        SelectTechnique(page, initial);
    }

    private void AddTechniqueCard(TechniquePage page, TechniqueDefinition definition) {
        var button = CreateButton(page.Selector.content, definition.Name, out var label);
        var buttonRect = (RectTransform)button.transform;
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 88f;
        label.fontSize = 18;
        label.alignment = TextAnchor.UpperLeft;
        label.rectTransform.anchorMin = Vector2.up;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(14f, -56f);
        label.rectTransform.offsetMax = new Vector2(-14f, -10f);
        var state = CreateText("CoachingState", buttonRect, "", 18, MutedColor);
        state.rectTransform.anchorMin = Vector2.zero;
        state.rectTransform.anchorMax = Vector2.right;
        state.rectTransform.offsetMin = new Vector2(14f, 8f);
        state.rectTransform.offsetMax = new Vector2(-14f, 30f);
        RegisterControl(button, buttonRect);

        var detail = CreateVerticalContent(page.Detail.viewport, definition.Id, 16f);
        var heading = CreateText("Technique", detail, definition.Name, 26, TextColor);
        heading.fontStyle = FontStyle.Bold;
        var inputs = CreateText("Inputs", detail, "", 18, AccentColor);
        var glyphs = CreateInputStrip(detail, definition.InputSequence);
        CreateText("Description", detail, definition.Description, 18, TextColor);
        AddToggle(detail, "Coach this technique", "", definition.Enabled);

        if (!string.IsNullOrWhiteSpace(definition.Target))
            AddSection(detail, definition.HasTiming ? "Timing target" : "Result", definition.Target);

        if (definition.HasTiming) {
            var range = definition.MarginMs.Description.AcceptableValues as AcceptableValueRange<float>;
            AddSlider(detail, "Practice margin", "Extra time allowed by the coach after the observed target.",
                definition.MarginMs, range?.MinValue ?? 0f, range?.MaxValue ?? 250f, "ms");
        }

        if (!string.IsNullOrWhiteSpace(definition.SourceLabel))
            CreateText("Reference", detail, "Reference: " + definition.SourceLabel, 18, MutedColor);
        if (!string.IsNullOrWhiteSpace(definition.SourceUrl))
            AddButton(detail, "Open technique reference", () => Application.OpenURL(definition.SourceUrl));

        var card = new TechniqueCard(definition, button, label, detail, inputs, glyphs);
        page.Cards.Add(card);
        button.onClick.AddListener(() => SelectTechnique(page, card));
        Bind(definition.Enabled, enabled => {
            state.text = enabled ? "Coaching on" : "Coaching off";
            state.color = enabled ? AccentColor : MutedColor;
        });
        detail.gameObject.SetActive(false);
    }

    private void SelectTechnique(TechniquePage page, TechniqueCard card) {
        CancelCapture();
        if (page.Selected != card) {
            if (page.Selected is { } previous) {
                previous.ScrollPosition = page.Detail.verticalNormalizedPosition;
                previous.Content.gameObject.SetActive(false);
                previous.Button.colors = ButtonColors();
                previous.Label.fontStyle = FontStyle.Normal;
            }
            page.Selected = card;
            card.Button.colors = ButtonColors(new Color(0.16f, 0.27f, 0.24f, 1f));
            card.Label.fontStyle = FontStyle.Bold;
            card.Content.gameObject.SetActive(true);
            page.Detail.content = card.Content;
            page.Detail.StopMovement();
        }

        RefreshTechniqueInputs(card);
        LayoutRebuilder.ForceRebuildLayoutImmediate(card.Content);
        page.Detail.verticalNormalizedPosition = card.ScrollPosition;
        if (IsOpen && selectedTab == page.Tab) RebuildNavigation();
    }

    private void RefreshTechniqueInputs() {
        if (selectedTab?.Techniques?.Selected is not { } card) return;
        RefreshTechniqueInputs(card);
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
            glyph.Image.color = sprite ? Color.white : ControlColor;
            glyph.Symbol.text = symbol;
        }
        card.Glyphs.Root.SetActive(anyGlyph);
    }

    private InputStrip CreateInputStrip(RectTransform parent, string sequence) {
        var root = CreateRect("BoundInputs", parent);
        var grid = root.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(88f, 76f);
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
        graphicRect.sizeDelta = new Vector2(72f, 44f);
        var graphic = AddImage(graphicRect, Color.white, false);
        graphic.preserveAspect = true;
        var symbol = CreateText("Symbol", graphicRect, "", 18, TextColor);
        symbol.alignment = TextAnchor.MiddleCenter;
        Stretch(symbol.rectTransform, 2f, 0f, 2f);
        var label = CreateText("Action", cell, InputLabels.ActionName(token), 18, MutedColor);
        label.alignment = TextAnchor.MiddleCenter;
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.right;
        label.rectTransform.offsetMin = Vector2.zero;
        label.rectTransform.offsetMax = new Vector2(0f, 26f);
        strip.Glyphs.Add(new InputGlyph(token, cell.gameObject, graphic, symbol));
    }

    private void ConfigureTechniqueNavigation(TechniquePage page) {
        if (page.Selected is not { } selected) return;
        focusOrder.Clear();
        focusOrder.Add(closeButton);
        for (int i = 0; i < tabs.Count; i++) focusOrder.Add(tabs[i].Button);
        for (int i = 0; i < page.Cards.Count; i++) focusOrder.Add(page.Cards[i].Button);
        Selectable? firstDetail = null;
        Selectable? previousDetail = null;
        for (int i = 0; i < pageControls.Count; i++) {
            var control = pageControls[i];
            if (!control.transform.IsChildOf(selected.Content)) continue;
            focusOrder.Add(control);
            firstDetail ??= control;
            var links = control.navigation;
            links.selectOnUp = previousDetail ?? selected.Button;
            links.selectOnDown = null;
            links.selectOnLeft = control is Slider ? null : selected.Button;
            control.navigation = links;
            if (previousDetail) {
                var previousLinks = previousDetail!.navigation;
                previousLinks.selectOnDown = control;
                previousDetail.navigation = previousLinks;
            }
            previousDetail = control;
        }

        for (int i = 0; i < page.Cards.Count; i++) {
            page.Cards[i].Button.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? page.Cards[i - 1].Button : closeButton,
                selectOnDown = i + 1 < page.Cards.Count ? page.Cards[i + 1].Button : null,
                selectOnLeft = page.Tab.Button,
                selectOnRight = firstDetail,
            };
        }
        for (int i = 0; i < tabs.Count; i++) {
            var links = tabs[i].Button.navigation;
            links.selectOnRight = selected.Button;
            tabs[i].Button.navigation = links;
        }
        var closeLinks = closeButton.navigation;
        closeLinks.selectOnDown = selected.Button;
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
        float contentWidth = window.sizeDelta.x - scrollArea.offsetMin.x + scrollArea.offsetMax.x - 38f;
        float listWidth = Mathf.Clamp(contentWidth * 0.26f, 220f, 264f);
        page.SelectorRect.offsetMax = new Vector2(listWidth, 0f);
        page.DetailRect.offsetMin = new Vector2(listWidth + 20f, 0f);
    }

    private ScrollRect CreateScrollPane(RectTransform parent, string name) {
        var rect = CreateRect(name, parent);
        AddImage(rect, new Color(0.075f, 0.093f, 0.096f, 1f), true);
        var pane = rect.gameObject.AddComponent<ScrollRect>();
        pane.horizontal = false;
        pane.vertical = true;
        pane.movementType = ScrollRect.MovementType.Clamped;
        pane.inertia = false;
        pane.scrollSensitivity = 42f;
        var viewport = CreateRect("Viewport", rect);
        Stretch(viewport, 14f, 14f, 20f, 14f);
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
