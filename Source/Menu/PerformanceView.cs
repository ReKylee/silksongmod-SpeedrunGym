using System;
using System.Collections.Generic;
using System.Globalization;
using SpeedrunGym.Coaching;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source.Menu;

internal sealed class PerformanceView : MonoBehaviour, IDisposable {
    private static readonly Color Ink = new(0.94f, 0.93f, 0.87f);
    private static readonly Color Muted = new(0.70f, 0.75f, 0.73f);
    private Font font = null!;
    private RectTransform contentRect = null!;
    private ScrollRect scroll = null!;
    private Action? navigationChanged;
    private Dropdown techniqueChoice = null!;
    private Dropdown metricChoice = null!;
    private Text summary = null!;
    private Text guidance = null!;
    private Text target = null!;
    private Text timingTitle = null!;
    private Text timingSummary = null!;
    private Text lateLabel = null!;
    private Text earlyLabel = null!;
    private Text marginLabel = null!;
    private Text empty = null!;
    private Text detail = null!;
    private Slider marginSlider = null!;
    private Text marginValue = null!;
    private GameObject marginRow = null!;
    private PerformancePlot timingPlot = null!;
    private PerformancePlot outcomePlot = null!;
    private TechniqueDefinition selected = null!;
    private readonly List<CoachMetric> availableMetrics = [];
    private bool refreshing;
    private bool userSelectedTechnique;
    private bool disposed;
    private float lastContentWidth;

    internal static PerformanceView Create(RectTransform host, Font font, Action<Selectable, RectTransform> register,
        Action? navigationChanged = null) {
        var root = Rect("Session performance", host);
        Stretch(root);
        var view = root.gameObject.AddComponent<PerformanceView>();
        view.font = font;
        view.navigationChanged = navigationChanged;
        view.CreateScroll(root);
        view.Build(register);
        view.Refresh();
        return view;
    }

    private void Build(Action<Selectable, RectTransform> register) {
        var root = contentRect;
        var choices = Rect("Selectors", root);
        Place(choices, 0, 0, 1, 44);
        techniqueChoice = Choice(choices, 0, 0.52f, register);
        var names = new List<Dropdown.OptionData>(TechniqueCatalog.All.Count);
        foreach (var technique in TechniqueCatalog.All) names.Add(new Dropdown.OptionData(technique.Name));
        techniqueChoice.AddOptions(names);
        techniqueChoice.onValueChanged.AddListener(_ => {
            userSelectedTechnique = true;
            scroll.verticalNormalizedPosition = 1f;
            SelectTechnique();
        });

        metricChoice = Choice(choices, 0.54f, 0.82f, register);
        metricChoice.onValueChanged.AddListener(_ => RefreshCharts());
        var clear = Button(choices, "Clear results", 0.84f, 1f, register);
        clear.onClick.AddListener(() => {
            userSelectedTechnique = true;
            selected.History.Clear();
            Refresh();
        });

        target = Label(root, "Target", 0, 56, 1, 42, 18, Muted);
        summary = Label(root, "Results", 0, 104, 1, 32, 23, Ink);
        outcomePlot = Plot(root, "Recent attempts", 0, 147, 1, 28, strip: true);
        Label(root, "Outcome legend", 0, 180, 1, 24, 18, Muted).text =
            "Green: good     Amber: adjust     Red: missed     Blue: observed";

        timingTitle = Label(root, "Timing title", 0, 218, 1, 30, 21, Ink);
        lateLabel = Label(root, "Late", 0, 258, 0.15f, 48, 18, Muted);
        marginLabel = Label(root, "Within margin", 0, 330, 0.15f, 48, 18, Muted);
        earlyLabel = Label(root, "Early", 0, 402, 0.15f, 48, 18, Muted);
        timingPlot = Plot(root, "Timing plot", 0.17f, 258, 1, 190, strip: false);
        empty = Label(root, "No measurements", 0.20f, 315, 0.96f, 80, 19, Ink);
        empty.alignment = TextAnchor.MiddleCenter;
        timingSummary = Label(root, "Timing summary", 0.17f, 456, 1, 40, 18, Muted);

        marginRow = Rect("Practice margin", root).gameObject;
        Place((RectTransform)marginRow.transform, 0, 496, 1, 38);
        Label((RectTransform)marginRow.transform, "Margin label", 0, 6, 0.24f, 28, 18, Ink).text = "Practice margin";
        var sliderRect = Rect("Margin slider", marginRow.transform);
        Place(sliderRect, 0.25f, 4, 0.72f, 26);
        Image(sliderRect, Color.clear).raycastTarget = true;
        var track = Rect("Track", sliderRect);
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(-16f, 4f);
        Image(track, new Color(0.20f, 0.26f, 0.25f));
        var handleArea = Rect("Handle area", sliderRect);
        Stretch(handleArea);
        handleArea.offsetMin = new Vector2(8f, 0f);
        handleArea.offsetMax = new Vector2(-8f, 0f);
        var handle = Rect("Handle", handleArea);
        handle.sizeDelta = new Vector2(14, 26);
        var handleImage = Image(handle, Color.white);
        handleImage.raycastTarget = true;
        marginSlider = sliderRect.gameObject.AddComponent<Slider>();
        marginSlider.minValue = 0;
        marginSlider.maxValue = 250;
        marginSlider.wholeNumbers = true;
        marginSlider.handleRect = handle;
        marginSlider.targetGraphic = handleImage;
        marginSlider.colors = PracticeMenu.ButtonColors(new Color(0.48f, 0.69f, 0.62f));
        register(marginSlider, (RectTransform)marginRow.transform);
        marginSlider.onValueChanged.AddListener(value => {
            if (refreshing) return;
            selected.MarginMs.Value = value;
            RefreshCharts();
        });
        marginValue = Label((RectTransform)marginRow.transform, "Margin value", 0.76f, 6, 1, 28, 18, Ink);
        guidance = Label(root, "Next attempt", 0, 540, 1, 34, 21, Ink);
        detail = Label(root, "Attempt detail", 0, 579, 1, 44, 18, Muted);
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

    private void SelectTechnique() {
        if (refreshing || disposed) return;
        refreshing = true;
        var nextTechnique = TechniqueCatalog.All[techniqueChoice.value];
        CoachMetric? previousMetric = selected == nextTechnique && availableMetrics.Count > 0
            ? availableMetrics[Mathf.Clamp(metricChoice.value, 0, availableMetrics.Count - 1)] : null;
        selected = nextTechnique;
        availableMetrics.Clear();
        var options = new List<Dropdown.OptionData>();
        foreach (CoachMetric metric in Enum.GetValues(typeof(CoachMetric))) {
            if (!selected.History.HasMetric(metric)) continue;
            availableMetrics.Add(metric);
            options.Add(new Dropdown.OptionData(MetricName(metric)));
        }
        if (availableMetrics.Count == 0) {
            availableMetrics.Add(CoachMetric.FollowUp);
            options.Add(new Dropdown.OptionData("Timing"));
        }
        metricChoice.ClearOptions();
        metricChoice.AddOptions(options);
        int metricIndex = previousMetric is { } previous ? availableMetrics.IndexOf(previous) : 0;
        metricChoice.SetValueWithoutNotify(Mathf.Max(0, metricIndex));
        bool interactive = options.Count > 1;
        bool controlsChanged = metricChoice.interactable != interactive;
        metricChoice.interactable = interactive;
        refreshing = false;
        RefreshCharts();
        if (controlsChanged) navigationChanged?.Invoke();
    }

    private void RefreshCharts() {
        if (refreshing || selected == null || disposed) return;
        refreshing = true;
        var history = selected.History;
        var metric = availableMetrics[Mathf.Clamp(metricChoice.value, 0, availableMetrics.Count - 1)];
        float margin = selected.MarginMs.Value;
        var counts = history.Summarize(metric, margin);
        int graded = counts.Good + counts.Almost + counts.Missed;
        summary.text = history.Count == 0 ? "No attempts yet" : graded == 0
            ? $"{counts.Observed} observed, without a grade"
            : $"{counts.Good} of {graded} recent graded attempts were good";
        target.text = selected.Target;
        outcomePlot.SetData(history, metric, margin);
        timingPlot.SetData(history, metric, margin);
        timingTitle.text = counts.Measured == 0 ? "Timing" : MetricName(metric) + " timing";
        string range = timingPlot.RangeMs.ToString("0", CultureInfo.InvariantCulture);
        lateLabel.text = "Late\n+" + range + " ms";
        marginLabel.text = "Margin\n+/- " + margin.ToString("0.#", CultureInfo.InvariantCulture) + " ms";
        earlyLabel.text = "Early\n-" + range + " ms";
        bool measured = counts.Measured > 0;
        empty.enabled = !measured;
        empty.text = history.Count == 0
            ? selected.Enabled.Value ? "Try the input sequence shown in the technique menu."
                : "Enable this technique, then try its input sequence."
            : "These attempts have no measured timing target.\nTheir outcomes still appear above.";
        timingPlot.enabled = measured;
        lateLabel.enabled = earlyLabel.enabled = marginLabel.enabled = measured;
        timingSummary.text = measured
            ? $"{counts.InMargin} of {counts.Measured} timings within your margin. Latest 40 attempts shown."
            : "Unknown timing is never counted as zero delay.";
        bool showMargin = selected.HasTiming || measured;
        bool controlsChanged = marginRow.activeSelf != showMargin;
        marginRow.SetActive(showMargin);
        marginSlider.SetValueWithoutNotify(margin);
        marginValue.text = "+/- " + margin.ToString("0.#", CultureInfo.InvariantCulture) + " ms";

        if (history.Count == 0) {
            guidance.text = selected.Enabled.Value ? "Ready to record" : "Enable this technique in its menu";
            detail.text = "Session history keeps the latest 128 attempts per technique, even when good-result toasts are hidden.";
        } else {
            var last = history[history.Count - 1];
            guidance.text = (last.Verdict == CoachVerdict.Good ? "Last success: " : "Last attempt: ") + last.Message;
            detail.text = last.Detail ?? "";
            if (measured && counts.Measured >= 3) {
                string trend = Math.Abs(counts.AverageOffsetMs) <= margin ? "Average timing is within your margin."
                    : counts.AverageOffsetMs > 0 ? "Your measured inputs tend to be late."
                    : "Your measured inputs tend to be early.";
                detail.text = trend + (detail.text.Length > 0 ? "\n" + detail.text : "");
            }
        }
        refreshing = false;
        LayoutAttemptText();
        if (controlsChanged) navigationChanged?.Invoke();
    }

    private void OnRectTransformDimensionsChange() {
        if (!contentRect || !guidance) return;
        float width = contentRect.rect.width;
        if (width <= 0f || Mathf.Approximately(width, lastContentWidth)) return;
        lastContentWidth = width;
        LayoutAttemptText();
    }

    private void LayoutAttemptText() {
        if (!guidance || contentRect.rect.width <= 0f) return;
        float timingHeight = Mathf.Max(28f, Mathf.Ceil(timingSummary.preferredHeight));
        Place(timingSummary.rectTransform, 0.17f, 456f, 1f, timingHeight);
        float top = 456f + timingHeight + 12f;
        Place((RectTransform)marginRow.transform, 0f, top, 1f, 38f);
        if (marginRow.activeSelf) top += 50f;
        float guidanceHeight = Mathf.Max(32f, Mathf.Ceil(guidance.preferredHeight));
        Place(guidance.rectTransform, 0f, top, 1f, guidanceHeight);
        top += guidanceHeight + 8f;
        bool hasDetail = !string.IsNullOrWhiteSpace(detail.text);
        detail.enabled = hasDetail;
        float detailHeight = hasDetail ? Mathf.Ceil(detail.preferredHeight) : 0f;
        Place(detail.rectTransform, 0f, top, 1f, detailHeight);
        contentRect.sizeDelta = new Vector2(0f, Mathf.Max(624f, top + detailHeight + 16f));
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
        contentRect.sizeDelta = new Vector2(0f, 624f);
        scroll.content = contentRect;
        AttachScrollbar(scroll, root);
    }

    private static void AttachScrollbar(ScrollRect owner, RectTransform parent) {
        var track = Rect("Scrollbar", parent);
        track.anchorMin = Vector2.right;
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-8f, 0f);
        track.offsetMax = Vector2.zero;
        Image(track, new Color(0.10f, 0.13f, 0.13f)).raycastTarget = true;
        var handle = Rect("Handle", track);
        Stretch(handle);
        var graphic = Image(handle, new Color(0.48f, 0.69f, 0.62f));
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
        CoachMetric.FollowUp => "Follow-up",
        CoachMetric.HeightAlignment => "Landing alignment",
        CoachMetric.Coyote => "Ledge jump",
        _ => metric.ToString(),
    };

    private Dropdown Choice(RectTransform parent, float left, float right, Action<Selectable, RectTransform> register) {
        var rect = Rect("Choice", parent);
        Place(rect, left, 0, right, 44);
        var background = Image(rect, Color.white);
        background.raycastTarget = true;
        var caption = Label(rect, "Current choice", 0, 0, 1, 44, 18, Ink);
        caption.rectTransform.offsetMin += new Vector2(12, 0);
        caption.rectTransform.offsetMax -= new Vector2(28, 0);
        caption.alignment = TextAnchor.MiddleLeft;
        var arrow = Label(rect, "Open list", 0.93f, 0, 1, 44, 18, Muted);
        arrow.text = "v";
        arrow.alignment = TextAnchor.MiddleCenter;
        var dropdown = rect.gameObject.AddComponent<PracticeDropdown>();
        dropdown.targetGraphic = background;
        dropdown.colors = PracticeMenu.ButtonColors();
        dropdown.captionText = caption;

        var template = Rect("Options", rect);
        template.anchorMin = Vector2.zero;
        template.anchorMax = Vector2.right;
        template.pivot = Vector2.up;
        template.sizeDelta = new Vector2(0, 256);
        template.anchoredPosition = new Vector2(0, -4);
        Image(template, new Color(0.07f, 0.10f, 0.10f)).raycastTarget = true;
        var viewport = Rect("Viewport", template);
        Stretch(viewport);
        viewport.offsetMax = new Vector2(-12f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect("Content", viewport);
        content.anchorMin = Vector2.up;
        content.anchorMax = Vector2.one;
        content.pivot = Vector2.up;
        content.sizeDelta = new Vector2(0, 36);
        var item = Rect("Option", content);
        Place(item, 0, 0, 1, 36);
        var itemBackground = Image(item, Color.white);
        itemBackground.raycastTarget = true;
        var check = Rect("Selected", item);
        Place(check, 0, 2, 0.012f, 32);
        var checkImage = Image(check, new Color(0.55f, 0.75f, 0.66f));
        var toggle = item.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = itemBackground;
        toggle.graphic = checkImage;
        toggle.colors = PracticeMenu.ButtonColors();
        toggle.navigation = new Navigation { mode = Navigation.Mode.Explicit };
        var itemLabel = Label(item, "Name", 0.04f, 0, 0.98f, 36, 18, Ink);
        itemLabel.alignment = TextAnchor.MiddleLeft;
        var scroll = template.gameObject.AddComponent<ScrollRect>();
        scroll.content = content;
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.inertia = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36;
        AttachScrollbar(scroll, template);
        dropdown.template = template;
        dropdown.itemText = itemLabel;
        template.gameObject.SetActive(false);
        register(dropdown, rect);
        return dropdown;
    }

    private Button Button(RectTransform parent, string title, float left, float right, Action<Selectable, RectTransform> register) {
        var rect = Rect(title, parent);
        Place(rect, left, 0, right, 44);
        var background = Image(rect, Color.white);
        background.raycastTarget = true;
        var label = Label(rect, "Label", 0, 0, 1, 44, 18, Ink);
        label.text = title;
        label.alignment = TextAnchor.MiddleCenter;
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.colors = PracticeMenu.ButtonColors();
        register(button, rect);
        return button;
    }

    private PerformancePlot Plot(RectTransform parent, string name, float left, float top, float right, float height, bool strip) {
        var rect = Rect(name, parent);
        Place(rect, left, top, right, height);
        var plot = rect.gameObject.AddComponent<PerformancePlot>();
        plot.raycastTarget = false;
        plot.IsOutcomeStrip = strip;
        return plot;
    }

    private Text Label(RectTransform parent, string name, float left, float top, float right, float height, int size, Color color) {
        var rect = Rect(name, parent);
        Place(rect, left, top, right, height);
        var label = rect.gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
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

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        if (this) Object.Destroy(gameObject);
    }
}

internal sealed class PerformancePlot : MaskableGraphic {
    private AttemptHistory? history;
    private CoachMetric metric;
    private float margin;
    private int timingStart;
    private int timingEnd;
    private int timingPoints;
    internal double RangeMs { get; private set; } = 50;
    internal bool IsOutcomeStrip { private get; set; }

    internal void SetData(AttemptHistory value, CoachMetric selectedMetric, float marginMs) {
        history = value;
        metric = selectedMetric;
        margin = marginMs;
        timingStart = Math.Max(0, history.Count - 40);
        timingEnd = history.Count;
        timingPoints = 0;
        RangeMs = Math.Max(50, margin * 3);
        if (!IsOutcomeStrip) {
            for (int i = timingStart; i < timingEnd; i++) {
                if (!history[i].TryGetMeasurement(metric, out var measured)) continue;
                timingPoints++;
                RangeMs = Math.Max(RangeMs, Math.Abs(measured.OffsetMs) * 1.15);
            }
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vertices) {
        vertices.Clear();
        var bounds = rectTransform.rect;
        Quad(vertices, bounds.xMin, bounds.yMin, bounds.xMax, bounds.yMax, new Color(0.07f, 0.10f, 0.10f));
        if (history == null || history.Count == 0) return;
        if (IsOutcomeStrip) { DrawOutcomes(vertices, bounds); return; }

        if (timingPoints == 0) return;
        float middle = bounds.center.y;
        float scale = (bounds.height / 2f - 10f) / (float)RangeMs;
        float band = Mathf.Max(1f, margin * scale);
        Quad(vertices, bounds.xMin, middle - band, bounds.xMax, middle + band, new Color(0.22f, 0.39f, 0.31f, 0.65f));
        Quad(vertices, bounds.xMin, middle - 0.5f, bounds.xMax, middle + 0.5f, new Color(0.63f, 0.75f, 0.68f));
        int index = 0;
        Vector2 previous = default;
        for (int i = timingStart; i < timingEnd; i++) {
            var attempt = history[i];
            if (!attempt.TryGetMeasurement(metric, out var measured)) continue;
            float x = bounds.xMin + 8f + (bounds.width - 16f) * (timingPoints == 1 ? 0.5f : (float)index / (timingPoints - 1));
            float y = middle + (float)measured.OffsetMs * scale;
            var point = new Vector2(x, y);
            if (index > 0) Line(vertices, previous, point, new Color(0.43f, 0.51f, 0.50f));
            Quad(vertices, x - 4, y - 4, x + 4, y + 4, OutcomeColor(attempt.Verdict));
            previous = point;
            index++;
        }
    }

    private void DrawOutcomes(VertexHelper vertices, Rect bounds) {
        int count = Math.Min(40, history!.Count);
        float width = bounds.width / 40f;
        for (int i = 0; i < count; i++) {
            float left = bounds.xMin + width * i;
            Quad(vertices, left, bounds.yMin + 2, left + width - 3, bounds.yMax - 2,
                OutcomeColor(history[history.Count - count + i].Verdict));
        }
    }

    private static Color OutcomeColor(CoachVerdict verdict) => verdict switch {
        CoachVerdict.Good => new(0.53f, 0.75f, 0.61f),
        CoachVerdict.Almost => new(0.88f, 0.70f, 0.40f),
        CoachVerdict.Missed => new(0.84f, 0.46f, 0.43f),
        _ => new(0.57f, 0.70f, 0.79f),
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
