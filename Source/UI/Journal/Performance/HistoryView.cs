using System;
using System.Collections.Generic;
using SpeedrunGym.Configuration;
using SpeedrunGym.Display;
using SpeedrunGym.Practice;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques;
using UnityEngine;
using UI = UnityEngine.UI;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Shares the attempt strip and last result between the practice and performance tabs.
/// </summary>
internal sealed class HistoryView {
    private readonly PerformanceSummary summary = new();
    private readonly JournalArt art;
    private readonly RectTransform root, heading, totals, plots;
    private readonly UI.Text count, recent, hint;
    private readonly UI.Button expand;
    private readonly Dictionary<Outcome, UI.Text> grades = [];
    private readonly List<MetricChart> charts = [];
    private readonly AttemptPlot outcomes;
    private readonly ResultTile latest;
    private readonly UI.LayoutElement cardSize;

    internal HistoryView(RectTransform parent, JournalControls controls, Action clear, Action performance) {
        art = controls.Art;
        root = Column(parent, "Attempts", 10);
        hint = art.Text(root, "", 18, Silver, TextAnchor.MiddleCenter);
        heading = Row(root, "History");
        count = art.Text(heading, "", 20, Gold);
        count.Size(0, 44, 1);
        controls.ActionButton(heading, "Clear", clear, out _).Size(112, 44);
        totals = Row(root, "Totals", 10);
        foreach (Outcome grade in Enum.GetValues(typeof(Outcome))) {
            var label = art.Text(totals, "", 18, grade.Tint(), TextAnchor.MiddleCenter);
            label.Size(0, 35, 1);
            grades.Add(grade, label);
        }
        expand = controls.ActionButton(root, "Recent results", performance, out recent, true);
        expand.Size(height: 36);
        outcomes = AttemptPlot.Create(root, art);
        outcomes.Size(height: 28);
        plots = Column(root, "Charts", 10);
        latest = new ResultTile(root, art);
        cardSize = latest.Root.Size();
    }

    /// <summary>
    /// Refreshes the selected technique after a tab switch or a history change.
    /// </summary>
    internal void Show(Training training, Settings settings, Technique entry, bool detail, float width) {
        var attempts = training.History[entry];
        var preferences = settings[entry];
        bool recorded = attempts.Count > 0;
        var waiting = recorded ? null : training.WaitingHint(entry);
        root.SetVisible(recorded || detail || waiting != null);
        hint.SetVisible(!recorded);
        heading.SetVisible(recorded && detail);
        totals.SetVisible(recorded && detail);
        if (!recorded || !detail) plots.SetVisible(false);
        expand.SetVisible(recorded && !detail);
        outcomes.SetVisible(recorded);
        latest.Root.SetVisible(recorded);
        if (!recorded) {
            hint.text = settings.Enabled.Value && preferences.Enabled.Value
                ? waiting ?? "Try the technique to see your results."
                : "Turn on tracking for this technique to record attempts.";
            return;
        }

        summary.Update(attempts, detail, preferences.MarginMs?.Value, preferences.LandingMarginMs?.Value);
        outcomes.Outcomes(attempts, summary);
        var result = attempts[^1];
        string title = ResultText.Title("Last attempt", result.Sequence);
        latest.Show(result.Outcome, title, ResultText.Message(result),
            ResultText.Details(result, timing: true, frames: settings.ShowFrames.Value), width);
        cardSize.preferredHeight = latest.Root.sizeDelta.y;

        if (detail) ShowCharts(attempts.Count);
        else ShowRecent();
    }

    /// <summary>
    /// Only the current targets change as the player drags a slider. The grade strip
    /// and last attempt still show the results recorded during play.
    /// </summary>
    internal void UpdateMargins(AttemptHistory attempts, TechniqueSettings preferences, bool detail) {
        if (attempts.Count == 0 || (!detail && summary.TimedAttempts == 0)) return;
        var previousScale = summary.TimeScale;
        int previousCount = summary.WithinMargin;
        summary.UpdateMargins(attempts, preferences.MarginMs?.Value, preferences.LandingMarginMs?.Value);
        if (!detail) {
            if (previousCount != summary.WithinMargin) ShowRecent();
            return;
        }

        int index = 0;
        foreach (var series in summary.Charts) {
            if (series.MarginMs.HasValue || previousScale != summary.TimeScale)
                charts[index].UpdateTiming(series, summary);
            index++;
        }
    }

    private void ShowRecent() {
        string label = summary.Count == 1 ? "1 attempt" : $"Last {summary.Count} attempts";
        if (summary.TimedAttempts == 0) {
            recent.text = $"{label}     View performance";
            return;
        }
        double rate = (double)summary.WithinMargin / summary.TimedAttempts;
        recent.text = $"{label}     {rate:0%} within margin ({summary.WithinMargin}/{summary.TimedAttempts} timed)" +
            $"     Median error {summary.MedianErrorMs:0.#} ms";
    }

    private void ShowCharts(int attempts) {
        count.text = attempts == 1 ? "1 attempt" : $"{attempts} attempts";
        if (attempts > summary.Count) count.text += $"     Showing the last {summary.Count}";
        foreach (var (grade, label) in grades)
            label.text = $"{summary[grade]} {ResultText.Label(grade)}";

        int visible = 0;
        foreach (var series in summary.Charts) {
            if (visible == charts.Count) charts.Add(new MetricChart(plots, art));
            charts[visible++].Show(series, summary);
        }
        plots.SetVisible(visible > 0);
        while (visible < charts.Count) charts[visible++].Root.SetVisible(false);
    }
}
