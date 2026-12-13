using System;
using BepInEx.Configuration;
using HarmonyLib;
using SpeedrunGym.Coaching;

namespace SpeedrunGym.Source.Moves;

internal static class JumpTimingDetector {
    private const double RepressWindowMs = 250;
    internal static ConfigEntry<bool> repress = null!;
    internal static ConfigEntry<bool> sprintjumpRelease = null!;

    private static ButtonTracker jumpButton;
    private static CoachTime? releasedAt;
    private static CoachTime? repressOpportunity;
    private static (CoachInterval Gap, CoachInterval AddedDelay)? pendingRepress;

    internal static void BindConfig(ConfigFile config) {
        repress = TechniqueCatalog.Get("jump-repress").Enabled;
        sprintjumpRelease = TechniqueCatalog.Get("sprint-height").Enabled;
    }

    internal static void OnInputCleared() {
        if (TechniqueCoach.PhysicalJumpHeld.HasValue) return;
        jumpButton.IgnoreLogicalReset();
        releasedAt = repressOpportunity = null;
        pendingRepress = null;
        JumpHeightGuide.OnInputCleared();
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!repress.Value) return;
        if (!TechniqueCoach.CanObserve(hero)) {
            Reset();
            return;
        }
        var now = CoachTime.Now;
        var edge = jumpButton.Observe(TechniqueCoach.PhysicalJumpHeld ?? hero.inputHandler.inputActions.Jump.IsPressed);
        if (hero.cState.onGround || hero.cState.dashing) {
            releasedAt = repressOpportunity = null;
            pendingRepress = null;
            return;
        }

        if (releasedAt is { } releaseSample && now.Frame > releaseSample.Frame)
            repressOpportunity ??= now;
        if (edge == ButtonEdge.Released) {
            releasedAt = now;
            repressOpportunity = null;
        } else if (edge == ButtonEdge.Pressed && releasedAt is { } release) {
            var interval = now - release;
            if (interval.Milliseconds <= RepressWindowMs && repressOpportunity is { } opportunity)
                pendingRepress = (interval, (now - opportunity).NonNegative);
            releasedAt = repressOpportunity = null;
        } else if (releasedAt is { } previous && (now - previous).Milliseconds > RepressWindowMs) {
            releasedAt = repressOpportunity = null;
        }
    }

    internal static void LateUpdate() {
        if (pendingRepress is { } repressDelay) {
            pendingRepress = null;
            if (WallJumpDetector.ClaimedPress) return;
            var verdict = CoachFeedback.DelayVerdict("jump-repress", repressDelay.AddedDelay);
            CoachFeedback.Report("jump-repress", "Air jump repress", verdict,
                verdict == CoachVerdict.Good ? "Jump released and repressed promptly."
                    : "Shorten the gap between releasing and repressing Jump.",
                $"Jump was released for {CoachFeedback.FormatInterval(repressDelay.Gap)}\n{CoachFeedback.FormatDelay("Repress", repressDelay.AddedDelay)}",
                new CoachMeasurement(CoachMetric.Repress, repressDelay.AddedDelay.Milliseconds));
        }
    }

    internal static void Reset() {
        jumpButton = default;
        releasedAt = repressOpportunity = null;
        pendingRepress = null;
    }
}

[HarmonyPatch]
internal static class JumpTimingPatches {
    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearJumpInputState))]
    private static void ClearJumpInputState() {
        try { JumpTimingDetector.OnInputCleared(); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearActionsInputState))]
    private static void ClearActionsInputState() {
        try { JumpTimingDetector.OnInputCleared(); } catch (Exception e) { Log.Error(e); }
    }
}
