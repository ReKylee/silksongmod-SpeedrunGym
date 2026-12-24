using System.Collections.Generic;
using System;
using UnityEngine.UI;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using static SpeedrunGym.UI.Widgets;

namespace SpeedrunGym.UI.Journal;

internal sealed class HistoryView {
    private readonly PerformanceSummary summary = new();
    private readonly RectTransform root, heading, totals, plots;
    private readonly Text count, recent, hint;
    private readonly List<(Verdict Grade, Text Value)> grades = [];
    private readonly List<Chart> charts = [];
    private readonly AttemptPlot outcomes;
    private readonly ResultTile latest;
    private readonly LayoutElement cardSize;
    private readonly JournalArt art;
    private readonly Settings settings;
    private readonly Button expand;

    internal HistoryView(RectTransform parent, JournalControls controls, Settings settings, Action clear, Action performance) {
        art = controls.Art;
        this.settings = settings;
        root = Column(parent, "Attempts", 10);
        hint = art.Text(root, "", 18, Silver, TextAnchor.MiddleCenter);
        heading = Row(root, "History");
        count = art.Text(heading, "", 20, Gold);
        count.Size(0, 44, 1);
        controls.ActionButton(heading, "Clear", clear, out _).Size(112, 44);
        totals = Row(root, "Totals", 10);
        foreach (Verdict grade in Enum.GetValues(typeof(Verdict))) {
            var label = art.Text(totals, "", 18, grade.Tint(), TextAnchor.MiddleCenter);
            label.Size(0, 35, 1);
            grades.Add((grade, label));
        }
        var strip = Column(root, "Recent results", 10);
        recent = art.Text(strip, "", 18, Ivory, TextAnchor.MiddleCenter);
        recent.Size(height: 36);
        recent.resizeTextForBestFit = true;
        recent.resizeTextMinSize = 14;
        recent.resizeTextMaxSize = 18;
        expand = controls.MakeButton(strip, recent, performance, plain: true);
        outcomes = AttemptPlot.Create(strip, art);
        outcomes.Size(height: 28);
        plots = Column(root, "Charts", 10);
        latest = new ResultTile(root, art);
        cardSize = latest.Root.Size();
    }

    internal void Show(Technique technique, bool detail, float width) {
        var history = technique.History;
        bool recorded = history.Count > 0;
        string? waiting = technique.Tracked ? technique.Hint : null;
        root.SetVisible(recorded || detail || waiting != null);
        hint.SetVisible(!recorded || waiting != null);
        if (waiting != null) hint.text = waiting;
        else if (!recorded) {
            var missing = technique.Missing;
            hint.text = missing != Ability.None ? Abilities.Explain(missing)
                : technique.Tracked ? "Try the technique to see your results."
                : "Turn on tracking for this technique to record attempts.";
        }
        heading.SetVisible(recorded && detail);
        totals.SetVisible(recorded && detail);
        plots.SetVisible(recorded && detail);
        expand.SetVisible(recorded);
        expand.interactable = !detail;
        recent.SetVisible(!detail);
        latest.Root.SetVisible(recorded);
        if (!recorded) return;
        summary.Update(history, detail ? 40 : 20, technique.Timing, detail);
        outcomes.Outcomes(history, summary.Count);
        ref readonly var result = ref history[history.Count - 1];
        latest.Show(result.Verdict, "Last attempt", result.Message, Metrics.Format(result, true, settings.ShowFrames.Value), width);
        cardSize.preferredHeight = latest.Root.sizeDelta.y;
        if (!detail) {
            var timing = summary.Timing;
            string label = summary.Count == 1 ? "1 attempt" : $"Last {summary.Count} attempts";
            recent.text = timing.Count == 0 ? $"{label}     View performance"
                : $"{label}     {timing.InMargin}/{timing.Count} timed within margin ({(double)timing.InMargin / timing.Count:0%})" +
                  $"     Median error {timing.Median:0.#} ms";
            return;
        }

        count.text = history.Count == 1 ? "1 attempt" : $"{history.Count} attempts";
        if (history.Count > summary.Count) count.text += $"     Showing the last {summary.Count}";
        foreach (var (grade, label) in grades) label.text = $"{summary[grade]} {grade}";
        int visible = 0;
        foreach (var metric in PerformanceSummary.AllMetrics) {
            if (summary[metric].Count == 0) continue;
            if (visible == charts.Count) charts.Add(new Chart(plots, art));
            charts[visible++].Show(metric, summary);
        }
        while (visible < charts.Count) charts[visible++].Root.SetVisible(false);
    }

    private sealed class Chart {
        internal readonly RectTransform Root;
        private readonly Text label, median, band, high, zero, low;
        private readonly AttemptPlot plot;

        internal Chart(RectTransform parent, JournalArt art) {
            Root = Box(parent, "Metric");
            Root.Frame(art[Motif.Readout]);
            Root.Size(height: 164);
            var header = Row(Root, "Summary", 4);
            header.TopRow(6, 36, 16);
            label = Field(TextAnchor.MiddleLeft, Ivory);
            median = Field(TextAnchor.MiddleCenter, Gold);
            band = Field(TextAnchor.MiddleRight, Silver);
            var graph = Box(Root, "Values");
            graph.Fill(12, 46, 16, 16);
            high = Tick(1, -10);
            zero = Tick(.5f, 0);
            low = Tick(0, 10);
            plot = AttemptPlot.Create(graph);
            plot.rectTransform.Fill(90);

            Text Field(TextAnchor align, Color ink) {
                var field = art.Text(header, "", 18, ink, align);
                field.Size(0, 34, 1);
                field.resizeTextForBestFit = true;
                field.resizeTextMinSize = 13;
                field.resizeTextMaxSize = 18;
                return field;
            }

            Text Tick(float at, float offset) {
                var value = art.Text(graph, "", 15, Silver, TextAnchor.MiddleRight);
                value.rectTransform.At(new Vector2(0, at), 0, offset, 76, 24);
                value.rectTransform.pivot = Left;
                return value;
            }
        }

        internal void Show(Metric metric, PerformanceSummary summary) {
            Root.SetVisible(true);
            var values = summary[metric];
            label.text = Metrics.Label(metric);
            bool direction = metric == Metric.CastDirection;
            bool time = Metrics.Timed(metric);
            bool signed = values.Min < 0 || metric is Metric.HeightGain or Metric.HeightAlignment
                or Metric.LandingOffset or Metric.WallJump;
            double extent = Math.Max(Math.Abs(values.Min), Math.Abs(values.Max));
            double max = direction ? 1 : time ? summary.TimeScale : Math.Max(.1, Math.Ceiling(extent * 10) / 10);
            if (metric == Metric.WallRise) max = Math.Max(max, HeightReference.FullHeight);
            double min = signed ? -max : 0;
            string unit = time ? " ms" : metric == Metric.Damage ? "" : " units";
            high.text = direction ? "Held" : $"{max:0.#}{unit}";
            zero.text = signed ? metric == Metric.HeightGain ? "Normal" : "0" : "";
            low.text = direction ? "Neutral" : $"{min:0.#}{unit}";
            median.text = direction ? $"{values.ZeroCount} neutral" : $"Median {values.Median:0.##}{unit}";
            band.text = direction ? $"{values.Count - values.ZeroCount} held"
                : values.MarginMs is { } ms ? $"{values.InMargin} of {values.Count} within {ms:0.#} ms"
                : values.Count == 1 ? "1 sample" : $"{values.Count} samples";
            plot.Series(values, summary.Count, min, max);
        }
    }
}
