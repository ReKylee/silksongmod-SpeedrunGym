using System;
using System.Text;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques;
using static SpeedrunGym.Sequences.Feedback;

namespace SpeedrunGym.Practice;

/// <summary>
/// Formats a recorded attempt for the journal and HUD. The result tile already shows the grade.
/// </summary>
internal static class ResultText {
    internal static string Title(string title, Sequence sequence) =>
        sequence.Label.Length == 0 ? title : $"{title} ({sequence.Label})";

    internal static string Label(Outcome outcome) => outcome switch {
        Outcome.Success => "Good",
        Outcome.Almost => "Almost",
        Outcome.Missed => "Missed",
        Outcome.Observed => "Observed",
        _ => throw new ArgumentOutOfRangeException(nameof(outcome))
    };

    internal static string Message(Result result) {
        StringBuilder? message = null;
        for (int i = 0; i < result.Feedback.Count; i++) {
            var line = result.Feedback[i].Message;
            if (!string.IsNullOrEmpty(line)) AppendLine(ref message, line);
        }
        return message?.ToString() ?? string.Empty;
    }

    /// <summary>
    /// The in-world cue has room for one suggestion. Prefer a corrective action over a description.
    /// </summary>
    internal static string? Compact(Result result) {
        // An interrupted combo ends with the missing action, after any earlier timing corrections.
        if (result is { Outcome: Outcome.Missed, Feedback: [.., Correction missing] }) return missing.Advice;
        string? cue = null;
        for (int i = 0; i < result.Feedback.Count; i++) {
            var item = result.Feedback[i];
            if (item is Correction mistake) return mistake.Advice;
            if (item is Blocked blocked) cue = blocked.Reason;
            if (item is Observation note) cue ??= note.Description;
        }
        return cue;
    }

    internal static string? Details(Result result, bool timing, bool frames) {
        StringBuilder? text = null;
        for (int i = 0; i < result.Feedback.Count; i++) {
            if (result.Feedback[i] is Measurement measurement && measurement.Detail(timing, frames) is { } line)
                AppendLine(ref text, line);
        }
        return text?.ToString();
    }

    private static void AppendLine(ref StringBuilder? text, string line) {
        if (text == null) text = new StringBuilder();
        else text.AppendLine();
        text.Append(line);
    }
}
