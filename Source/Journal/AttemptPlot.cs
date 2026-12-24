using System;
using UnityEngine;
using UnityEngine.Sprites;
using UnityEngine.UI;
using SpeedrunGym.Display;
using SpeedrunGym.Practice;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class AttemptPlot : MaskableGraphic {
    private AttemptHistory? history;
    private JournalArt? art;
    private MetricStats? data;
    private int count;
    private double min, range;

    public override Texture mainTexture => art == null ? base.mainTexture : art[Motif.Checked].texture;

    internal static AttemptPlot Create(RectTransform parent, JournalArt? icons = null) {
        var plot = Box(parent, icons == null ? "Trend and distribution" : "Attempts").gameObject.AddComponent<AttemptPlot>();
        plot.raycastTarget = false;
        plot.art = icons;
        return plot;
    }

    internal void Outcomes(AttemptHistory attempts, int visible) {
        history = attempts;
        count = visible;
        SetVerticesDirty();
    }

    internal void Series(MetricStats samples, int slots, double low, double high) {
        data = samples;
        count = slots;
        min = low;
        range = high - low;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh) {
        mesh.Clear();
        Rect area = rectTransform.rect;
        if (area.width <= 0 || area.height <= 0 || count < 1) return;
        if (history != null && art != null) {
            int length = Math.Min(count, history.Count);
            if (length == 0) return;
            float step = area.width / length;
            float half = Mathf.Min(area.height, step) / 2;
            for (int i = 0; i < length; i++) {
                var grade = history[history.Count - length + i].Verdict;
                float center = area.xMin + (i + .5f) * step;
                var icon = new Rect(center - half, area.center.y - half, 2 * half, 2 * half);
                Rectangle(mesh, icon, grade.Tint(), DataUtility.GetOuterUV(art[grade.Icon()]));
            }
            return;
        }

        if (data == null || data.Count == 0 || range <= 0 || area.width < 126 || area.height < 16) return;
        Rectangle(mesh, area, new Color(.06f, .08f, .12f));
        area.yMin += 6;
        area.yMax -= 6;
        if (data.MinimumMs is { } lower && data.MarginMs is { } upper) {
            float bottom = area.yMin + area.height * Fraction(lower);
            float top = area.yMin + area.height * Fraction(upper);
            Rectangle(mesh, Rect.MinMaxRect(area.xMin, bottom, area.xMax, top), new Color(Jade.r, Jade.g, Jade.b, .16f));
        }
        var zero = area.yMin + Fraction(0) * area.height;
        Rectangle(mesh, new Rect(area.xMin, zero - .5f, area.width, 1), new Color(.26f, .30f, .36f));
        Plot(mesh, area, data);
    }

    private float Fraction(double sample) => Mathf.Clamp01((float)((sample - min) / range));

    private void Plot(VertexHelper mesh, Rect area, MetricStats series) {
        const int levels = 11;
        const float bars = 106;
        Span<(int Total, int Within)> bins = stackalloc (int, int)[levels];
        bins.Clear();
        int largest = 0;
        float spacing = (area.width - bars - 14) / count;
        float radius = Mathf.Min(spacing * .38f, 4);
        Color outside = series.MarginMs.HasValue ? Amber : Sky;
        var prior = Vector2.zero;
        int last = -2;
        foreach (var point in series.Samples) {
            float proportion = Fraction(point.Value);
            ref var bin = ref bins[Mathf.RoundToInt(proportion * (levels - 1))];
            if (point.Within) bin.Within++;
            largest = Mathf.Max(largest, ++bin.Total);

            var center = new Vector2(area.xMin + (point.Slot + .5f) * spacing, area.yMin + proportion * area.height);
            // Missing observations leave a gap at their original attempt number.
            if (point.Slot == last + 1) {
                var normal = Vector2.Perpendicular(center - prior).normalized;
                Quad(mesh, prior + normal, center + normal, center - normal, prior - normal, Silver);
            }
            var x = radius * Vector2.right;
            var y = radius * Vector2.up;
            Quad(mesh, center - x, center + y, center + x, center - y, point.Within ? Jade : outside);
            last = point.Slot;
            prior = center;
        }

        float height = area.height / (levels - 1);
        for (int i = 0; i < levels; i++) {
            var (total, inside) = bins[i];
            if (total == 0) continue;
            float y = area.yMin + (i - .35f) * height;
            var bar = new Rect(area.xMax - bars, y, bars * total / largest, height * .7f);
            Rectangle(mesh, bar, outside);
            if (inside == 0) continue;
            bar.width = bars * inside / largest;
            Rectangle(mesh, bar, Jade);
        }
    }

    private static void Rectangle(VertexHelper mesh, Rect rect, Color ink, Vector4 uv = default) =>
        Quad(mesh, rect.min, new Vector2(rect.xMin, rect.yMax), rect.max, new Vector2(rect.xMax, rect.yMin), ink, uv);

    private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ink, Vector4 uv = default) {
        int start = mesh.currentVertCount;
        mesh.AddVert(a, ink, new Vector2(uv.x, uv.y));
        mesh.AddVert(b, ink, new Vector2(uv.x, uv.w));
        mesh.AddVert(c, ink, new Vector2(uv.z, uv.w));
        mesh.AddVert(d, ink, new Vector2(uv.z, uv.y));
        mesh.AddTriangle(start, start + 1, start + 2);
        mesh.AddTriangle(start, start + 2, start + 3);
    }
}
