using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu {
    private PerformanceView? performance;
    private Tab? resultsTab;

    private sealed class TechniqueCard {
        internal readonly TechniqueDefinition Definition;
        internal readonly RectTransform Row;
        internal readonly Button Button;
        internal readonly Text Label;
        internal readonly GameObject SelectionMark;
        internal readonly RectTransform Content;
        internal readonly Button Switch;
        internal readonly PracticeMenuFocus Focus;
        internal Image Emblem = null!;
        internal InputStrip? Glyphs;
        internal ResultCard LastResult = null!;
        internal LayoutElement ResultSize = null!;
        internal Text? NeedleTrace;
        internal float ScrollPosition = 1f;

        internal TechniqueCard(TechniqueDefinition definition, RectTransform row, Button button, Text label,
            GameObject selectionMark, RectTransform content, Button toggle) {
            Definition = definition;
            Row = row;
            Button = button;
            Label = label;
            SelectionMark = selectionMark;
            Content = content;
            Switch = toggle;
            Focus = button.GetComponent<PracticeMenuFocus>();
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
                StyleTechnique(previous, false);
            }
            page.Selected = card;
            page.Detail.content = card?.Content;
            page.Detail.StopMovement();
            if (card == null) return;
            if (card.Glyphs == null) BuildDetail(card);
            StyleTechnique(card, true);
            card.Content.gameObject.SetActive(true);
        }
        if (card == null) return;
        RefreshTechniqueInputs(card);
        LayoutRebuilder.ForceRebuildLayoutImmediate(card.Content);
        page.Detail.verticalNormalizedPosition = card.ScrollPosition;
    }

    private void RefreshTechniqueInputs(TechniqueCard card) {
        if (card.Glyphs == null) return;
        if (IsOpen && selectedTab?.Techniques is { } page && page.Selected == card) {
            card.Emblem.sprite = art.Techniques.Get(card.Definition) ?? art.Wings;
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
        if (IsOpen && selectedTab == page.Tab && page.Selected is { } card)
            RefreshLastAttempt(page, card);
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
        CreateScrollbar(pane, slim: !surface);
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
