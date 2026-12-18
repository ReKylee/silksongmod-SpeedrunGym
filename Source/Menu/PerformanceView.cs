using System;
using System.Collections.Generic;
using System.Globalization;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source.Menu;

internal sealed class PerformanceView : MonoBehaviour, IDisposable {
    private static readonly CoachMetric[] Metrics = (CoachMetric[])Enum.GetValues(typeof(CoachMetric));
    private readonly List<CoachMetric> availableMetrics = [];
    private readonly Text[] outcomeCounts = new Text[4];
    private Font font = null!;
    private JournalArt art = null!;
    private RectTransform contentRect = null!;
    private ScrollRect scroll = null!;
    private Action? navigationChanged;
    private RectTransform selectorRow = null!;
    private RectTransform techniqueHost = null!;
    private Dropdown techniqueChoice = null!;
    private Button clearResults = null!;
    private Text target = null!;
    private RectTransform recentSection = null!;
    private Text summary = null!;
    private Text emptyResults = null!;
    private RectTransform outcomeLegend = null!;
    private RectTransform outcomeAxis = null!;
    private PerformancePlot outcomePlot = null!;
    private RectTransform timingSection = null!;
    private RectTransform metricHost = null!;
    private Dropdown metricChoice = null!;
    private RectTransform chart = null!;
    private Text lateLabel = null!;
    private Text earlyLabel = null!;
    private Text targetLabel = null!;
    private RectTransform timingAxis = null!;
    private PerformancePlot timingPlot = null!;
    private Text emptyTiming = null!;
    private Text timingSummary = null!;
    private RectTransform marginRow = null!;
    private Slider marginSlider = null!;
    private Text marginValue = null!;
    private RectTransform nextSection = null!;
    private Text latestVerdict = null!;
    private Text guidance = null!;
    private Text detail = null!;
    private TechniqueDefinition selected = null!;
    private bool refreshing;
    private bool layingOut;
    private bool userSelectedTechnique;
    private bool listening;
    private bool disposed;
    private float lastContentWidth;

    internal static PerformanceView Create(RectTransform host, Font font, JournalArt art, Action<Selectable, RectTransform> register,
        Action? navigationChanged = null) {
        var root = Rect("Session performance", host);
        Stretch(root);
        var view = root.gameObject.AddComponent<PerformanceView>();
        view.font = font;
        view.art = art;
        view.navigationChanged = navigationChanged;
        view.CreateScroll(root);
        view.BuildSelectors(register);
        view.BuildRecentResults();
        view.BuildTiming(register);
        view.BuildNextAttempt();
        CoachFeedback.Enabled.SettingChanged += view.OnSettingsChanged;
        view.listening = true;
        view.Refresh();
        return view;
    }

    private void BuildSelectors(Action<Selectable, RectTransform> register) {
        Label(contentRect, "Technique", "Technique", 18, MenuPalette.Muted, 0, 0, 1, 24);
        selectorRow = Rect("Technique selection", contentRect);
        techniqueHost = Rect("Technique choice", selectorRow);
        techniqueChoice = PracticeDropdown.Create(techniqueHost, font, art);
        register(techniqueChoice, techniqueHost);
        var names = new List<Dropdown.OptionData>(TechniqueCatalog.All.Count);
        foreach (var technique in TechniqueCatalog.All) names.Add(new Dropdown.OptionData(technique.Name));
        techniqueChoice.AddOptions(names);
        techniqueChoice.onValueChanged.AddListener(_ => {
            userSelectedTechnique = true;
            scroll.verticalNormalizedPosition = 1f;
            SelectTechnique();
        });

        clearResults = Button(selectorRow, "Clear results", register);
        clearResults.onClick.AddListener(() => {
            userSelectedTechnique = true;
            selected.History.Clear();
            Refresh();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(techniqueChoice.gameObject);
        });
        target = Label(contentRect, "Target", "", 18, MenuPalette.Muted);
    }

    private void BuildRecentResults() {
        recentSection = Rect("Recent results", contentRect);
        Heading(recentSection, "Recent results");
        summary = Label(recentSection, "Attempt count", "", 18, MenuPalette.Muted);
        emptyResults = Label(recentSection, "Start practicing", "", 20, MenuPalette.Text);
        outcomeLegend = Rect("Outcome counts", recentSection);
        outcomeCounts[0] = Label(outcomeLegend, "Good", "", 20, MenuPalette.Good);
        outcomeCounts[1] = Label(outcomeLegend, "Almost", "", 20, MenuPalette.Almost);
        outcomeCounts[2] = Label(outcomeLegend, "Missed", "", 20, MenuPalette.Missed);
        outcomeCounts[3] = Label(outcomeLegend, "Observed", "", 20, MenuPalette.Observed);
        outcomePlot = Plot(recentSection, "Recent attempts", strip: true);
        outcomeAxis = Timeline(recentSection);
    }

    private void BuildTiming(Action<Selectable, RectTransform> register) {
        timingSection = Rect("Timing", contentRect);
        Divider(timingSection);
        Heading(timingSection, "Timing", 20f);
        metricHost = Rect("Input phase", timingSection);
        metricChoice = PracticeDropdown.Create(metricHost, font, art);
        register(metricChoice, metricHost);
        metricChoice.onValueChanged.AddListener(_ => RefreshCharts());

        chart = Rect("Timing chart", timingSection);
        lateLabel = Label(chart, "Late", "", 18, MenuPalette.Muted);
        targetLabel = Label(chart, "Target", "Target\n0 ms", 18, MenuPalette.Accent);
        earlyLabel = Label(chart, "Early", "", 18, MenuPalette.Muted);
        timingPlot = Plot(chart, "Measured timing", strip: false);
        timingAxis = Timeline(timingSection);
        emptyTiming = Label(timingSection, "No timing", "", 20, MenuPalette.Text);
        timingSummary = Label(timingSection, "Timing summary", "", 18, MenuPalette.Muted);

        marginRow = Rect("Practice margin", timingSection);
        Label(marginRow, "Margin label", "Practice margin", 18, MenuPalette.Text, 0, 0, 0.65f, 26);
        marginValue = Label(marginRow, "Margin value", "", 18, MenuPalette.Accent, 0.65f, 0, 1, 26);
        marginValue.alignment = TextAnchor.UpperRight;
        var sliderRect = Rect("Margin slider", marginRow);
        Place(sliderRect, 0, 32, 1, 28);
        Image(sliderRect, Color.clear).raycastTarget = true;
        var track = Rect("Track", sliderRect);
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(-16f, 4f);
        Image(track, MenuPalette.Border);
        var fill = Rect("Fill", track);
        Stretch(fill);
        Image(fill, MenuPalette.Accent);
        var handleArea = Rect("Handle area", sliderRect);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(8f, 0f);
        handleArea.offsetMax = new Vector2(-8f, 0f);
        var handle = Rect("Handle", handleArea);
        handle.sizeDelta = new Vector2(26, 28);
        var handleImage = Image(handle, Color.white);
        handleImage.raycastTarget = true;
        art.StyleHandle(handleImage);
        marginSlider = sliderRect.gameObject.AddComponent<Slider>();
        marginSlider.minValue = 0;
        marginSlider.maxValue = 250;
        marginSlider.wholeNumbers = true;
        marginSlider.fillRect = fill;
        marginSlider.handleRect = handle;
        marginSlider.targetGraphic = handleImage;
        marginSlider.colors = PracticeMenu.ButtonColors(MenuPalette.Accent);
        register(marginSlider, marginRow);
        marginSlider.onValueChanged.AddListener(value => {
            if (!refreshing) selected.MarginMs.Value = value;
        });
    }

    private void BuildNextAttempt() {
        nextSection = Rect("Next attempt", contentRect);
        Divider(nextSection);
        Heading(nextSection, "Last attempt", 20f);
        latestVerdict = Label(nextSection, "Latest result", "", 18, MenuPalette.Text, 0, 58, 1, 26);
        guidance = Label(nextSection, "Guidance", "", 21, MenuPalette.Text);
        detail = Label(nextSection, "Attempt detail", "", 18, MenuPalette.Muted);
    }

    private void OnEnable() { if (techniqueChoice) Refresh(); }

    internal void Refresh() {
        if (disposed || !techniqueChoice) return;
        if (!userSelectedTechnique && (selected == null || selected.History.Count == 0)) {
            int fallback = -1;
            for (int i = 0; i < TechniqueCatalog.All.Count; i++) {
                var technique = TechniqueCatalog.All[i];
                if (technique.Enabled.Value && fallback < 0) fallback = i;
                if (technique.History.Count == 0) continue;
                fallback = i;
                break;
            }
            if (fallback >= 0) techniqueChoice.SetValueWithoutNotify(fallback);
        }
        SelectTechnique();
    }

    internal void SelectTechnique(TechniqueDefinition technique) {
        if (disposed || !techniqueChoice) return;
        for (int i = 0; i < TechniqueCatalog.All.Count; i++) {
            if (!ReferenceEquals(TechniqueCatalog.All[i], technique)) continue;
            userSelectedTechnique = true;
            techniqueChoice.SetValueWithoutNotify(i);
            scroll.verticalNormalizedPosition = 1f;
            SelectTechnique();
            return;
        }
    }

    private void SelectTechnique() {
        if (refreshing || disposed) return;
        refreshing = true;
        bool controlsChanged;
        try {
            var nextTechnique = TechniqueCatalog.All[techniqueChoice.value];
            CoachMetric? previousMetric = selected == nextTechnique && availableMetrics.Count > 0
                ? availableMetrics[Mathf.Clamp(metricChoice.value, 0, availableMetrics.Count - 1)] : null;
            if (selected != nextTechnique) {
                UnsubscribeTechnique();
                selected = nextTechnique;
                selected.MarginMs.SettingChanged += OnSettingsChanged;
                selected.Enabled.SettingChanged += OnSettingsChanged;
            }

            target.text = "Target: " + selected.Target;
            availableMetrics.Clear();
            var options = new List<Dropdown.OptionData>();
            foreach (var metric in Metrics) {
                if (!selected.History.HasMetric(metric)) continue;
                availableMetrics.Add(metric);
                options.Add(new Dropdown.OptionData(MetricName(metric)));
            }
            if (availableMetrics.Count == 0) {
                availableMetrics.Add(CoachMetric.FollowUp);
                options.Add(new Dropdown.OptionData("No timing recorded"));
            }
            metricChoice.ClearOptions();
            metricChoice.AddOptions(options);
            int metricIndex = previousMetric is { } previous ? availableMetrics.IndexOf(previous) : 0;
            metricChoice.SetValueWithoutNotify(Mathf.Max(0, metricIndex));
            bool interactive = options.Count > 1;
            controlsChanged = metricChoice.interactable != interactive;
            metricChoice.interactable = interactive;
        } finally {
            refreshing = false;
        }
        RefreshCharts();
        if (controlsChanged) navigationChanged?.Invoke();
    }

    private void RefreshCharts() {
        if (refreshing || selected == null || disposed) return;
        refreshing = true;
        bool controlsChanged;
        try {
            var history = selected.History;
            var metric = availableMetrics[Mathf.Clamp(metricChoice.value, 0, availableMetrics.Count - 1)];
            float margin = selected.MarginMs.Value;
            var counts = history.Summarize(metric, margin);
            bool hasAttempts = history.Count > 0;
            summary.text = history.Count switch {
                0 => "No attempts yet",
                1 => "1 recent attempt",
                _ => history.Count.ToString(CultureInfo.InvariantCulture) + " recent attempts",
            };
            if (history.Count > 40) summary.text += ". Latest 40 shown below.";
            emptyResults.text = !CoachFeedback.Enabled.Value
                ? "Turn on coaching at the top of the menu, then practice this technique."
                : !selected.Enabled.Value
                    ? "Enable this technique in " + CategoryName(selected.Category) + ", then practice this technique."
                    : "Try this technique to record your first attempt.";
            emptyResults.gameObject.SetActive(!hasAttempts);
            outcomeLegend.gameObject.SetActive(hasAttempts);
            outcomePlot.gameObject.SetActive(hasAttempts);
            outcomeAxis.gameObject.SetActive(hasAttempts);
            outcomeCounts[0].text = counts.Good + " Good";
            outcomeCounts[1].text = counts.Almost + " Almost";
            outcomeCounts[2].text = counts.Missed + " Missed";
            outcomeCounts[3].text = counts.Observed + " Observed";
            outcomePlot.SetData(history, metric, margin);

            controlsChanged = clearResults.interactable != hasAttempts;
            clearResults.interactable = hasAttempts;
            bool hasTiming = counts.Measured > 0;
            bool showTiming = selected.HasTiming || hasTiming;
            controlsChanged |= timingSection.gameObject.activeSelf != showTiming;
            timingSection.gameObject.SetActive(showTiming);
            controlsChanged |= metricHost.gameObject.activeSelf != hasTiming;
            metricHost.gameObject.SetActive(hasTiming);
            timingPlot.SetData(history, metric, margin);
            bool showChart = timingPlot.DisplayedMeasurements > 0;
            chart.gameObject.SetActive(showChart);
            timingAxis.gameObject.SetActive(showChart);
            emptyTiming.gameObject.SetActive(!showChart);
            emptyTiming.text = hasTiming
                ? "The latest 40 attempts have no recorded timing for this input phase."
                : "Timing will appear after a measured attempt.";
            string range = timingPlot.RangeMs.ToString("0.#", CultureInfo.InvariantCulture);
            bool elapsed = metric == CoachMetric.DashToSwing;
            controlsChanged |= marginRow.gameObject.activeSelf == elapsed;
            marginRow.gameObject.SetActive(!elapsed);
            lateLabel.text = elapsed ? "Slower\n" + range + " ms" : "Late\n+" + range + " ms";
            targetLabel.enabled = !elapsed;
            earlyLabel.text = elapsed ? "Faster\n0 ms" : "Early\n-" + range + " ms";
            timingSummary.text = !hasTiming ? "" : elapsed
                ? $"Average dash to swing  {counts.AverageOffsetMs:0.#} ms"
                : $"{counts.InMargin} of {counts.Measured} measured timings are within your margin.";
            if (!elapsed && counts.Measured >= 3) {
                double average = counts.AverageOffsetMs;
                timingSummary.text += Math.Abs(average) <= margin
                    ? "\nAverage timing is within your margin."
                    : "\nAverage timing is " + Math.Abs(average).ToString("0.#", CultureInfo.InvariantCulture)
                        + (average > 0 ? " ms late." : " ms early.");
            }
            marginSlider.SetValueWithoutNotify(margin);
            marginValue.text = "+/- " + margin.ToString("0.#", CultureInfo.InvariantCulture) + " ms";

            nextSection.gameObject.SetActive(hasAttempts);
            if (hasAttempts) {
                var last = history[history.Count - 1];
                latestVerdict.text = "Latest result: " + OutcomeName(last.Verdict);
                latestVerdict.color = PerformancePlot.OutcomeColor(last.Verdict);
                guidance.text = last.Message;
                detail.text = last.Detail ?? "";
            }
        } finally {
            refreshing = false;
        }
        LayoutContent();
        if (controlsChanged) navigationChanged?.Invoke();
    }

    private void OnSettingsChanged(object sender, EventArgs args) {
        if (!disposed && isActiveAndEnabled) RefreshCharts();
    }

    private void OnRectTransformDimensionsChange() {
        if (!contentRect || !guidance) return;
        float width = contentRect.rect.width;
        if (width <= 0f || Mathf.Approximately(width, lastContentWidth)) return;
        LayoutContent();
    }

    private void LayoutContent() {
        if (layingOut || selected == null || !guidance || contentRect.rect.width <= 0f) return;
        layingOut = true;
        try {
            float width = contentRect.rect.width;
            lastContentWidth = width;
            bool narrow = width < 520f;
            float selectorsHeight = narrow ? 100f : 44f;
            Place(selectorRow, 0, 28, 1, selectorsHeight);
            float choiceRight = narrow ? 1f : 1f - 152f / width;
            Place(techniqueHost, 0, 0, choiceRight, 44);
            Place((RectTransform)clearResults.transform, Mathf.Max(0f, 1f - 140f / width), narrow ? 56f : 0f, 1, 44);
            float top = 28f + selectorsHeight + 14f;
            top += PlaceBody(target, top, width) + 26f;

            if (nextSection.gameObject.activeSelf) {
                top += 4f;
                float nextHeight = 94f;
                nextHeight += PlaceBody(guidance, nextHeight, width) + 10f;
                bool hasDetail = !string.IsNullOrWhiteSpace(detail.text);
                detail.gameObject.SetActive(hasDetail);
                if (hasDetail) nextHeight += PlaceBody(detail, nextHeight, width);
                Place(nextSection, 0, top, 1, nextHeight);
                top += nextHeight + 24;
            }
            float recentHeight = LayoutRecent(width);
            Place(recentSection, 0, top, 1, recentHeight);
            top += recentHeight;
            if (timingSection.gameObject.activeSelf) {
                top += 22f;
                float timingHeight = LayoutTiming(width);
                Place(timingSection, 0, top, 1, timingHeight);
                top += timingHeight;
            }
            contentRect.sizeDelta = new Vector2(0f, top + 20f);
        } finally {
            layingOut = false;
        }
    }

    private float LayoutRecent(float width) {
        float top = 34f + PlaceBody(summary, 34f, width) + 12f;
        if (selected.History.Count == 0) return top + PlaceBody(emptyResults, top, width);
        int columns = width >= 640f ? 4 : width >= 320f ? 2 : 1;
        float legendHeight = Mathf.Ceil(4f / columns) * 32f;
        Place(outcomeLegend, 0, top, 1, legendHeight);
        for (int i = 0; i < outcomeCounts.Length; i++) {
            int column = i % columns;
            Place(outcomeCounts[i].rectTransform, (float)column / columns, i / columns * 32f,
                (float)(column + 1) / columns, 28);
        }
        float plotTop = top + legendHeight + 8f;
        Place(outcomePlot.rectTransform, 0, plotTop, 1, 24);
        Place(outcomeAxis, 0, plotTop + 30f, 1, 24);
        return plotTop + 54f;
    }

    private float LayoutTiming(float width) {
        float top = 76f;
        bool narrow = width < 520f;
        if (metricHost.gameObject.activeSelf) {
            float left = narrow ? 0f : Mathf.Max(0.36f, 1f - 280f / width);
            Place(metricHost, left, narrow ? 58f : 14f, 1, 44);
            if (narrow) top = 116f;
        }
        if (chart.gameObject.activeSelf) {
            Place(chart, 0, top, 1, 190);
            float plotLeft = Mathf.Min(0.36f, 116f / width);
            Place(lateLabel.rectTransform, 0, 0, plotLeft, 48);
            Place(targetLabel.rectTransform, 0, 72, plotLeft, 48);
            Place(earlyLabel.rectTransform, 0, 142, plotLeft, 48);
            Place(timingPlot.rectTransform, plotLeft, 0, 1, 190);
            Place(timingAxis, plotLeft, top + 198f, 1, 24);
            top += 234f;
        } else {
            top += PlaceBody(emptyTiming, top, width) + 16f;
        }
        bool hasSummary = !string.IsNullOrEmpty(timingSummary.text);
        timingSummary.gameObject.SetActive(hasSummary);
        if (hasSummary) top += PlaceBody(timingSummary, top, width) + 18f;
        if (!marginRow.gameObject.activeSelf) return top;
        Place(marginRow, 0, top, 1, 60);
        return top + 60f;
    }

    private static float PlaceBody(Text text, float top, float width) {
        text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        float height = Mathf.Ceil(Mathf.Max(text.fontSize * 1.4f, text.preferredHeight));
        Place(text.rectTransform, 0, top, 1, height);
        return height;
    }

    private void CreateScroll(RectTransform root) {
        scroll = root.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.inertia = false;
        scroll.scrollSensitivity = 42f;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        var viewport = Rect("Viewport", root);
        Stretch(viewport);
        viewport.offsetMax = new Vector2(-20f, 0f);
        Image(viewport, Color.clear).raycastTarget = true;
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;
        contentRect = Rect("Content", viewport);
        contentRect.anchorMin = contentRect.pivot = Vector2.up;
        contentRect.anchorMax = Vector2.one;
        contentRect.sizeDelta = new Vector2(0f, 640f);
        scroll.content = contentRect;
        AttachScrollbar(scroll, root);
    }

    private static void AttachScrollbar(ScrollRect owner, RectTransform parent) {
        var track = Rect("Scrollbar", parent);
        track.anchorMin = Vector2.right;
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-8f, 0f);
        track.offsetMax = Vector2.zero;
        Image(track, MenuPalette.Control).raycastTarget = true;
        var handle = Rect("Handle", track);
        Stretch(handle);
        var graphic = Image(handle, MenuPalette.Accent);
        graphic.raycastTarget = true;
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.handleRect = handle;
        scrollbar.targetGraphic = graphic;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };
        owner.verticalScrollbar = scrollbar;
        owner.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private static string MetricName(CoachMetric metric) => metric switch {
        CoachMetric.FollowUp => "Follow-up input",
        CoachMetric.DashToSwing => "Dash to swing",
        CoachMetric.HeightAlignment => "Landing alignment",
        CoachMetric.Coyote => "Ledge jump",
        _ => metric + " input",
    };

    private static string CategoryName(TechniqueCategory category) => category switch {
        TechniqueCategory.Movement => "Movement",
        TechniqueCategory.Combat => "Combat",
        _ => "Input timing",
    };

    private static string OutcomeName(CoachVerdict verdict) => verdict switch {
        CoachVerdict.Good => "Good",
        CoachVerdict.Almost => "Almost",
        CoachVerdict.Missed => "Missed",
        _ => "Observed",
    };

    private Button Button(RectTransform parent, string title, Action<Selectable, RectTransform> register) {
        var rect = Rect(title, parent);
        var background = JournalArt.Frame(Image(rect, Color.white), art.Button);
        background.raycastTarget = true;
        var label = Label(rect, "Label", title, 18, MenuPalette.Text, 0, 0, 1, 44);
        label.alignment = TextAnchor.MiddleCenter;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.colors = PracticeMenu.ButtonColors();
        register(button, rect);
        return button;
    }

    private void Heading(RectTransform parent, string title, float top = 0f) {
        var label = Label(parent, title, title, 23, MenuPalette.Text, 0, top, 1, 32);
        label.fontStyle = FontStyle.Bold;
    }

    private static void Divider(RectTransform parent) {
        var line = Rect("Divider", parent);
        Place(line, 0, 0, 1, 1);
        Image(line, MenuPalette.Border);
    }

    private RectTransform Timeline(RectTransform parent) {
        var axis = Rect("Attempt order", parent);
        Label(axis, "Earlier", "Earlier attempts", 18, MenuPalette.Muted, 0, 0, 0.7f, 24);
        var latest = Label(axis, "Latest", "Latest", 18, MenuPalette.Muted, 0.7f, 0, 1, 24);
        latest.alignment = TextAnchor.UpperRight;
        return axis;
    }

    private static PerformancePlot Plot(RectTransform parent, string name, bool strip) {
        var rect = Rect(name, parent);
        var plot = rect.gameObject.AddComponent<PerformancePlot>();
        plot.raycastTarget = false;
        plot.IsOutcomeStrip = strip;
        return plot;
    }

    private Text Label(RectTransform parent, string name, string value, int size, Color color,
        float left = 0f, float top = 0f, float right = 1f, float height = 28f) {
        var rect = Rect(name, parent);
        Place(rect, left, top, right, height);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.text = value;
        label.color = color;
        label.alignment = TextAnchor.UpperLeft;
        label.horizontalOverflow = HorizontalWrapMode.Wrap;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }

    private static RectTransform Rect(string name, Transform parent) {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static void Stretch(RectTransform rect) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void Place(RectTransform rect, float left, float top, float right, float height) {
        rect.anchorMin = new Vector2(left, 1);
        rect.anchorMax = new Vector2(right, 1);
        rect.pivot = Vector2.up;
        rect.offsetMin = new Vector2(0, -top - height);
        rect.offsetMax = new Vector2(0, -top);
    }

    private static Image Image(RectTransform rect, Color color) {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void UnsubscribeTechnique() {
        if (selected == null) return;
        selected.MarginMs.SettingChanged -= OnSettingsChanged;
        selected.Enabled.SettingChanged -= OnSettingsChanged;
    }

    private void OnDestroy() {
        UnsubscribeTechnique();
        if (listening) CoachFeedback.Enabled.SettingChanged -= OnSettingsChanged;
        listening = false;
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        OnDestroy();
        if (this) Object.Destroy(gameObject);
    }
}

internal sealed class PerformancePlot : MaskableGraphic {
    private AttemptHistory? history;
    private CoachMetric metric;
    private float margin;
    private int timingStart;
    private int timingEnd;
    internal int DisplayedMeasurements { get; private set; }
    internal double RangeMs { get; private set; } = 50;
    internal bool IsOutcomeStrip { private get; set; }

    internal void SetData(AttemptHistory value, CoachMetric selectedMetric, float marginMs) {
        history = value;
        metric = selectedMetric;
        margin = marginMs;
        timingStart = Math.Max(0, history.Count - 40);
        timingEnd = history.Count;
        DisplayedMeasurements = 0;
        RangeMs = metric == CoachMetric.DashToSwing ? 50 : Math.Max(50, margin * 3);
        if (!IsOutcomeStrip) {
            for (int i = timingStart; i < timingEnd; i++) {
                if (!history[i].TryGetMeasurement(metric, out var measured)) continue;
                DisplayedMeasurements++;
                RangeMs = Math.Max(RangeMs, Math.Abs(measured.OffsetMs) * 1.15);
            }
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertices) {
        vertices.Clear();
        var bounds = rectTransform.rect;
        Quad(vertices, bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax, MenuPalette.Surface);
        if (history == null || history.Count == 0) return;
        if (IsOutcomeStrip) { DrawOutcomes(vertices, bounds); return; }

        if (DisplayedMeasurements == 0) return;
        bool elapsed = metric == CoachMetric.DashToSwing;
        float zero = elapsed ? bounds.yMin + 10f : bounds.center.y;
        float scale = (bounds.yMax - 10f - zero) / (float)RangeMs;
        if (!elapsed) {
            float band = Mathf.Max(1f, margin * scale);
            var bandColor = MenuPalette.Good;
            bandColor.a = 0.16f;
            Quad(vertices, bounds.xMin, zero - band, bounds.xMax, zero + band, bandColor);
            Quad(vertices, bounds.xMin, zero - 0.5f, bounds.xMax, zero + 0.5f, MenuPalette.Accent);
        }
        Quad(vertices, bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMin + 1f, MenuPalette.Border);
        Quad(vertices, bounds.xMin, bounds.yMax - 1f, bounds.xMax, bounds.yMax, MenuPalette.Border);
        int index = 0;
        Vector2 previous = default;
        for (int i = timingStart; i < timingEnd; i++) {
            var attempt = history[i];
            if (!attempt.TryGetMeasurement(metric, out var measured)) continue;
            float x = bounds.xMin + 8f + (bounds.width - 16f)
                * (DisplayedMeasurements == 1 ? 1f : (float)index / (DisplayedMeasurements - 1));
            float y = zero + (float)measured.OffsetMs * scale;
            var point = new Vector2(x, y);
            if (index > 0) Line(vertices, previous, point, MenuPalette.Muted);
            Quad(vertices, x - 4, y - 4, x + 4, y + 4, OutcomeColor(attempt.Verdict));
            previous = point;
            index++;
        }
    }

    private void DrawOutcomes(VertexHelper vertices, Rect bounds) {
        int count = Math.Min(40, history!.Count);
        float width = bounds.width / count;
        float gap = Mathf.Min(4f, width * 0.2f);
        for (int i = 0; i < count; i++) {
            float left = bounds.xMin + width * i;
            Quad(vertices, left + gap / 2f, bounds.yMin + 2, left + width - gap / 2f, bounds.yMax - 2,
                OutcomeColor(history[history.Count - count + i].Verdict));
        }
    }

    internal static Color OutcomeColor(CoachVerdict verdict) => verdict switch {
        CoachVerdict.Good => MenuPalette.Good,
        CoachVerdict.Almost => MenuPalette.Almost,
        CoachVerdict.Missed => MenuPalette.Missed,
        _ => MenuPalette.Observed,
    };

    private static void Quad(VertexHelper vertices, float left, float bottom, float right, float top, Color color) {
        int index = vertices.currentVertCount;
        vertices.AddVert(new Vector3(left, bottom), color, Vector2.zero);
        vertices.AddVert(new Vector3(left, top), color, Vector2.zero);
        vertices.AddVert(new Vector3(right, top), color, Vector2.zero);
        vertices.AddVert(new Vector3(right, bottom), color, Vector2.zero);
        vertices.AddTriangle(index, index + 1, index + 2);
        vertices.AddTriangle(index, index + 2, index + 3);
    }

    private static void Line(VertexHelper vertices, Vector2 a, Vector2 b, Color color) {
        Vector2 normal = new Vector2(a.y - b.y, b.x - a.x).normalized;
        int index = vertices.currentVertCount;
        vertices.AddVert(a + normal, color, Vector2.zero);
        vertices.AddVert(b + normal, color, Vector2.zero);
        vertices.AddVert(b - normal, color, Vector2.zero);
        vertices.AddVert(a - normal, color, Vector2.zero);
        vertices.AddTriangle(index, index + 1, index + 2);
        vertices.AddTriangle(index, index + 2, index + 3);
    }
}
