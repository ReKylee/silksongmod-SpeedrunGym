using System;
using SpeedrunGym.Display;
using SpeedrunGym.Practice;
using UnityEngine;
using UnityEngine.Sprites;
using UI = UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Draws an entire row in one mesh. The outcome strip samples the journal atlas.
/// The charts use solid colors and leave a gap for each unmeasured attempt.
/// </summary>
internal sealed class AttemptPlot : UI.MaskableGraphic {
    internal const float ChartInset = 16;
    internal const float AxisWidth = 90;
    private const float BarWidth = 106;
    private const float DistributionWidth = BarWidth + 14;
    private const float MinimumPlotWidth = DistributionWidth + 6;
    private const int Levels = 11;

    private AttemptHistory? history;
    private JournalArt? art;
    private MetricStats? data;
    private int count;
    private bool alignWithCharts;
    private double min, range;

    public override Texture mainTexture => art == null ? base.mainTexture : art[Motif.Checked].texture;

    internal static AttemptPlot Create(RectTransform parent, JournalArt? icons = null) {
        var rect = Box(parent, icons == null ? "Trend and distribution" : "Attempts");
        var plot = rect.gameObject.AddComponent<AttemptPlot>();
        plot.raycastTarget = false;
        plot.art = icons;
        return plot;
    }

    internal void Outcomes(AttemptHistory attempts, PerformanceSummary summary) {
        history = attempts;
        count = summary.Count;
        alignWithCharts = summary.Charts.Count > 0;
        SetVerticesDirty();
    }

    internal void Series(MetricStats samples, int slots, double low, double high) {
        data = samples;
        count = slots;
        min = low;
        range = high - low;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(UI.VertexHelper mesh) {
        mesh.Clear();
        Rect area = rectTransform.rect;
        if (area.width <= 0 || area.height <= 0 || count < 1) return;
        if (history != null && art != null) {
            DrawOutcomes(mesh, area, history, art);
            return;
        }

        if (data == null || range <= 0 || area.width < MinimumPlotWidth || area.height < 16) return;
        Rectangle(mesh, area, new Color(.06f, .08f, .12f));
        area.yMin += 6;
        area.yMax -= 6;
        if (data.MarginMs is { } limit) {
            float bottom = area.yMin + area.height * Fraction(-limit);
            float top = area.yMin + area.height * Fraction(limit);
            Rectangle(mesh, Rect.MinMaxRect(area.xMin, bottom, area.xMax, top), new Color(Jade.r, Jade.g, Jade.b, .16f));
        }
        float zero = area.yMin + Fraction(0) * area.height;
        Rectangle(mesh, new Rect(area.xMin, zero - .5f, area.width, 1), new Color(.26f, .30f, .36f));
        DrawSeries(mesh, area, data);
    }

    private void DrawOutcomes(UI.VertexHelper mesh, Rect area, AttemptHistory attempts, JournalArt icons) {
        int length = Math.Min(count, attempts.Count);
        if (length == 0) return;
        // Place each grade over its sample column, leaving the axis and histogram empty.
        if (alignWithCharts && area.width >= 2 * ChartInset + AxisWidth + MinimumPlotWidth) {
            area.xMin += ChartInset + AxisWidth;
            area.xMax -= ChartInset + DistributionWidth;
        }
        float step = area.width / length;
        float half = Mathf.Min(area.height, step) / 2;
        for (int i = 0; i < length; i++) {
            var grade = attempts[attempts.Count - length + i].Outcome;
            float center = area.xMin + (i + .5f) * step;
            var icon = new Rect(center - half, area.center.y - half, 2 * half, 2 * half);
            Rectangle(mesh, icon, grade.Tint(), DataUtility.GetOuterUV(icons[grade.Icon()]));
        }
    }

    private float Fraction(double sample) => Mathf.Clamp01((float)((sample - min) / range));

    private struct Bin {
        internal int Total;
        internal int Graded;
        internal int Within;
    }

    private void DrawSeries(UI.VertexHelper mesh, Rect area, MetricStats series) {
        Span<Bin> bins = stackalloc Bin[Levels];
        bins.Clear();
        int largest = 0;
        float spacing = (area.width - DistributionWidth) / count;
        float radius = Mathf.Min(spacing * .38f, 4);
        var x = radius * Vector2.right;
        var y = radius * Vector2.up;
        var prior = Vector2.zero;
        int last = -2;
        foreach (var point in series.Samples) {
            float proportion = Fraction(point.Value);
            ref var bin = ref bins[Mathf.RoundToInt(proportion * (Levels - 1))];
            if (point.Graded) bin.Graded++;
            if (point.Within) bin.Within++;
            largest = Mathf.Max(largest, ++bin.Total);

            var center = new Vector2(area.xMin + (point.Slot + .5f) * spacing, area.yMin + proportion * area.height);
            if (point.Slot == last + 1) {
                var normal = Vector2.Perpendicular(center - prior).normalized;
                Quad(mesh, prior + normal, center + normal, center - normal, prior - normal, Silver);
            }
            var ink = !point.Graded ? Sky : point.Within ? Jade : Amber;
            Quad(mesh, center - x, center + y, center + x, center - y, ink);
            last = point.Slot;
            prior = center;
        }
        DrawDistribution(mesh, area, bins, largest);
    }

    private static void DrawDistribution(UI.VertexHelper mesh, Rect area, ReadOnlySpan<Bin> bins, int largest) {
        float height = area.height / (bins.Length - 1);
        for (int i = 0; i < bins.Length; i++) {
            var bin = bins[i];
            if (bin.Total == 0) continue;
            float y = area.yMin + (i - .35f) * height;
            var bar = new Rect(area.xMax - BarWidth, y, BarWidth * bin.Total / largest, height * .7f);
            if (bin.Total > bin.Graded) Rectangle(mesh, bar, Sky);
            if (bin.Graded > bin.Within) {
                bar.width = BarWidth * bin.Graded / largest;
                Rectangle(mesh, bar, Amber);
            }
            if (bin.Within == 0) continue;
            bar.width = BarWidth * bin.Within / largest;
            Rectangle(mesh, bar, Jade);
        }
    }

    private static void Rectangle(UI.VertexHelper mesh, Rect rect, Color ink, Vector4 uv = default) =>
        Quad(mesh, rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, new Vector2(rect.xMax, rect.yMin), ink, uv);

    private static void Quad(UI.VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ink, Vector4 uv = default) {
        int start = mesh.currentVertCount;
        mesh.AddVert(a, ink, new Vector2(uv.x, uv.y));
        mesh.AddVert(b, ink, new Vector2(uv.x, uv.w));
        mesh.AddVert(c, ink, new Vector2(uv.z, uv.w));
        mesh.AddVert(d, ink, new Vector2(uv.z, uv.y));
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
