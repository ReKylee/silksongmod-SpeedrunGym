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
            var line = result.Feedback[i] switch {
                Correction mistake => $"{mistake.Problem} {mistake.Advice}",
                Blocked blocked => blocked.Reason,
                Observation note => note.Description,
                _ => null
            };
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
            var line = result.Feedback[i] switch {
                Duration duration when timing => $"{duration.Name}  {Format(duration, frames)}",
                Duration { Frames: { } count } duration when frames => $"{duration.Name}  {FrameCount(count)}",
                Height height when float.IsFinite(height.Value) => $"{height.Name}  {height.Value:0.###} units",
                Damage damage => $"{damage.Name}  {damage.Value}",
                ButtonState button => $"{button.Name}  {(button.Held ? "Held" : "Neutral")}",
                _ => null
            };
            if (line != null) AppendLine(ref text, line);
        }
        return text?.ToString();
    }

    private static string Format(Duration duration, bool frames) {
        double ms = duration.Value.TotalMilliseconds;
        var text = ms switch {
            0 when duration.Target.HasValue && !duration.Landing => "0 ms  First opportunity",
            // A 60.4 ms delay misses a 60 ms target. Rounding both to 60 would hide the mistake.
            _ when duration.Target is { } target && Math.Abs(Math.Abs(ms) - target.TotalMilliseconds) < .5 =>
                $"{ms:+0.####;-0.####;0} ms",
            > 0 and < .5 => "<1 ms",
            < 0 and > -.5 => "<1 ms early",
            _ when duration.Landing || duration.Target.HasValue => $"{ms:+0;-0;0} ms",
            _ => $"{ms:0} ms"
        };
        if (!frames || duration.Frames is not { } count) return text;
        return $"{text} ({FrameCount(count)})";
    }

    private static string FrameCount(int count) => $"{count} {(count is 1 or -1 ? "frame" : "frames")}";

    private static void AppendLine(ref StringBuilder? text, string line) {
        if (text == null) text = new StringBuilder();
        else text.AppendLine();
        text.Append(line);
    }
}
