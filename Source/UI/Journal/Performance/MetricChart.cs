using System;
using SpeedrunGym.Display;
using SpeedrunGym.Practice;
using UnityEngine;
using UI = UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;
using static SpeedrunGym.Sequences.Feedback;

namespace SpeedrunGym.Journal;

/// <summary>
/// Shows a measurement's trend and distribution on the same vertical scale.
/// </summary>
internal sealed class MetricChart {
    internal RectTransform Root { get; }
    private readonly UI.Text label, median, band, high, zero, low;
    private readonly AttemptPlot plot;

    internal MetricChart(RectTransform parent, JournalArt art) {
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

        UI.Text Field(TextAnchor align, Color ink) {
            var field = art.Text(header, "", 18, ink, align);
            field.Size(0, 34, 1);
            field.resizeTextForBestFit = true;
            field.resizeTextMinSize = 13;
            field.resizeTextMaxSize = 18;
            return field;
        }

        UI.Text Tick(float at, float offset) {
            var value = art.Text(graph, "", 15, Silver, TextAnchor.MiddleRight);
            value.rectTransform.At(new Vector2(0, at), 0, offset, 76, 24);
            value.rectTransform.pivot = Left;
            return value;
        }
    }

    internal void Show(MetricStats series, PerformanceSummary summary) {
        Root.SetVisible(true);
        label.text = series.Name;
        if (series.Measurement is ButtonState) {
            high.text = "Held";
            low.text = "Neutral";
            zero.text = "";
            median.text = $"{series.ZeroCount} neutral";
            band.text = $"{series.Count - series.ZeroCount} held";
            plot.Series(series, summary.Count, 0, 1);
            return;
        }

        double extent = Math.Max(Math.Abs(series.Min), Math.Abs(series.Max));
        double max = series.Measurement switch {
            Duration => summary.TimeScale,
            Damage => Math.Max(1, extent),
            _ => Math.Max(.1, Math.Ceiling(extent * 10) / 10)
        };
        string unit = series.Measurement switch {
            Duration => " ms",
            Height => " units",
            _ => ""
        };
        median.text = $"Median {series.Median:0.##}{unit}";
        SetScale(series, summary.Count, max, unit);
    }

    internal void UpdateTiming(MetricStats series, PerformanceSummary summary) {
        if (series.Measurement is Duration) SetScale(series, summary.Count, summary.TimeScale, " ms");
    }

    private void SetScale(MetricStats series, int slots, double max, string unit) {
        bool signed = series.Min < 0 || series.Measurement is Duration { Landing: true };
        double min = signed ? -max : 0;
        high.text = $"{max:0.#}{unit}";
        zero.text = signed ? "0" : "";
        low.text = $"{min:0.#}{unit}";
        band.text = series.MarginMs is { } ms ? $"{series.InMargin} of {series.GradedCount} within {ms:0.#} ms"
            : series.Count == 1 ? "1 sample" : $"{series.Count} samples";
        plot.Series(series, slots, min, max);
    }
}
