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
    }

    internal static CoachVerdict DelayVerdict(string techniqueId, CoachInterval delay) =>
        new CoachMeasurement(CoachMetric.FollowUp, delay.Milliseconds).IsWithin(TechniqueCatalog.Get(techniqueId).MarginMs.Value)
            ? CoachVerdict.Good : CoachVerdict.Almost;

    internal static void Report(string techniqueId, string techniqueName, CoachVerdict verdict,
        string correction, string? timingDetail = null, CoachMeasurement? measurement = null,
        string? compactMessage = null,
        CoachMeasurement? secondaryMeasurement = null, CoachMeasurement? tertiaryMeasurement = null) {
        if (!Enabled.Value) return;
        var technique = TechniqueCatalog.Get(techniqueId);
        if (!technique.Enabled.Value) return;
        technique.History.Record(new CoachAttempt(verdict, correction, timingDetail, measurement,
            secondaryMeasurement, tertiaryMeasurement));
        if (verdict == CoachVerdict.Good && !ShowGood.Value
            || verdict == CoachVerdict.Observed && !ShowObserved.Value) return;

        string title = WorldToastManager.Placement == ToastPlacement.NearHero ? techniqueName : technique.Name;
        WorldToastManager.ShowCoach(techniqueId, title, verdict, correction,
            ShowTiming.Value ? timingDetail : null, compactMessage);
    }

    internal static string FormatInterval(CoachInterval interval) {
        string milliseconds = $"{Math.Abs(interval.Milliseconds):0} ms";
        return ShowFrames.Value ? $"{milliseconds} ({Math.Abs(interval.Frames)} frames)" : milliseconds;
    }

    internal static string FormatDelay(string action, CoachInterval delay) =>
        delay.Frames == 0 && delay.Milliseconds <= 0
            ? $"{action}: first opportunity"
            : $"{action}: {FormatInterval(delay)} late";

    internal static void ReportDelay(string id, string name, CoachInterval? delay,
        string success, string correction) {
        if (delay is not { } measured) {
            Report(id, name, CoachVerdict.Observed, success, "Timing reference unavailable");
            return;
        }

        var verdict = DelayVerdict(id, measured);
        Report(id, name, verdict, verdict == CoachVerdict.Good ? success : correction,
            FormatDelay("Follow-up", measured), new CoachMeasurement(CoachMetric.FollowUp, measured.Milliseconds));
    }
}
