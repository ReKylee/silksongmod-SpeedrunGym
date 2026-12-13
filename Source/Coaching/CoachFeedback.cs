using System;
using BepInEx.Configuration;
using SpeedrunGym.Source.WorldToasts;

namespace SpeedrunGym.Coaching;

internal static class CoachFeedback {
    internal static ConfigEntry<bool> Enabled = null!;
    internal static ConfigEntry<bool> ShowGood = null!;
    internal static ConfigEntry<bool> ShowObserved = null!;
    internal static ConfigEntry<bool> ShowTiming = null!;
    internal static ConfigEntry<bool> ShowFrames = null!;
    internal static ConfigEntry<float> GoodWindowMs = null!;

    internal static void BindConfig(ConfigFile config) {
        Enabled = config.Bind("Coaching", "Enabled", true,
            "Show coaching for the selected drills. Practice utilities remain available when coaching is off.");
        ShowGood = config.Bind("Feedback", "Show good attempts", true,
            "Show successful observed transitions. Good describes the measured part of an attempt.");
        ShowObserved = config.Bind("Feedback", "Show ungraded observations", true,
            "Show useful context when an exact timing window or animation cancel cannot be confirmed.");
        ShowTiming = config.Bind("Feedback", "Show timing details", true,
            "Include early or late timing below the correction. Uses game time, including practice slowdown.");
        ShowFrames = config.Bind("Feedback", "Include observed frames", false,
            "Include rendered frame counts alongside game-time milliseconds. These are not fixed 60 Hz frames.");
        GoodWindowMs = config.Bind("Feedback", "Good timing tolerance in ms", 35f,
            new ConfigDescription("Acceptable delay after an observed action becomes available. This changes coaching strictness, not the game's input buffer.",
                new AcceptableValueRange<float>(0, 250)));
    }

    internal static CoachVerdict DelayVerdict(CoachInterval delay) =>
        delay.Milliseconds <= GoodWindowMs.Value ? CoachVerdict.Good : CoachVerdict.Almost;

    internal static void Report(string techniqueId, string techniqueName, CoachVerdict verdict,
        string correction, string? timingDetail = null) {
        if (!Enabled.Value || verdict == CoachVerdict.Good && !ShowGood.Value
            || verdict == CoachVerdict.Observed && !ShowObserved.Value) return;

        WorldToastManager.ShowCoach(techniqueId, techniqueName, verdict, correction,
            ShowTiming.Value ? timingDetail : null);
    }

    internal static string FormatInterval(CoachInterval interval) {
        string milliseconds = $"{Math.Abs(interval.Milliseconds):0} ms";
        return ShowFrames.Value ? $"{milliseconds} ({Math.Abs(interval.Frames)} frames)" : milliseconds;
    }

    internal static string FormatDelay(string action, CoachInterval delay) =>
        delay.Frames == 0 && delay.Milliseconds <= 0
            ? $"{action} on the first observed opportunity"
            : $"{action} {FormatInterval(delay)} after it became available";

    internal static void ReportDelay(string id, string name, CoachInterval? delay,
        string success, string correction) {
        if (delay is not { } measured) {
            Report(id, name, CoachVerdict.Observed, success, "The earliest opportunity was not observed");
            return;
        }

        var verdict = DelayVerdict(measured);
        Report(id, name, verdict, verdict == CoachVerdict.Good ? success : correction,
            FormatDelay("Follow-up", measured));
    }
}
