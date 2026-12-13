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
    private static CoachInterval? pendingRepress;
    private static bool sprintJumpActive;
    private static bool wasRising;
    private static CoachTime? apexAt;
    private static (CoachTime At, float Velocity, CoachTime? Apex)? pendingRelease;

    internal static void BindConfig(ConfigFile config) {
        repress = config.Bind("Coaching - Inputs", "Air jump repress", false,
            "Coach how quickly Jump is released and pressed again in the air. Logical input resets are ignored.");
        sprintjumpRelease = config.Bind("Coaching - Inputs", "Sprint jump height", false,
            "Coach releasing Jump near the observed peak of a sprint jump when practicing full height.");
    }

    internal static void OnInputCleared() {
        jumpButton.IgnoreLogicalReset();
        releasedAt = null;
        pendingRepress = null;
    }

    internal static void OnShuttleCockJump() {
        sprintJumpActive = true;
        wasRising = true;
        apexAt = null;
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!repress.Value && !sprintjumpRelease.Value) return;
        var now = CoachTime.Now;
        var edge = jumpButton.Observe(hero.inputHandler.inputActions.Jump.IsPressed);
        if (hero.cState.onGround || hero.cState.dashing) {
            releasedAt = null;
            sprintJumpActive = false;
            apexAt = null;
            return;
        }

        float velocity = hero.rb2d.linearVelocity.y;
        if (sprintJumpActive && wasRising && velocity <= 0) apexAt ??= now;
        wasRising = velocity > 0;
        if (edge == ButtonEdge.Released) {
            releasedAt = now;
            if (sprintJumpActive && sprintjumpRelease.Value) pendingRelease = (now, velocity, apexAt);
            sprintJumpActive = false;
        } else if (edge == ButtonEdge.Pressed && releasedAt is { } release) {
            var interval = now - release;
            if (repress.Value && interval.Milliseconds <= RepressWindowMs) pendingRepress = interval;
            releasedAt = null;
        } else if (releasedAt is { } previous && (now - previous).Milliseconds > RepressWindowMs) {
            releasedAt = null;
        }
    }

    internal static void LateUpdate() {
        if (pendingRelease is { } release) {
            pendingRelease = null;
            if (release.Velocity > 0) {
                CoachFeedback.Report("sprint-height", "Sprint jump height", CoachVerdict.Almost,
                    "Hold Jump longer for full height. Hornet was still rising when you released.",
                    "Released before the observed peak");
            } else if (release.Apex is { } apex) {
                var delay = release.At - apex;
                var verdict = CoachFeedback.DelayVerdict(delay);
                CoachFeedback.Report("sprint-height", "Sprint jump height", verdict,
                    verdict == CoachVerdict.Good ? "Jump released near the observed peak."
                        : "Release Jump sooner if you want to act at the peak.",
                    $"Released {CoachFeedback.FormatInterval(delay)} after the first falling sample");
            } else {
                CoachFeedback.Report("sprint-height", "Sprint jump height", CoachVerdict.Observed,
                    "Jump released while falling.", "The peak was not observed");
            }
        }
        if (pendingRepress is { } repressDelay) {
            pendingRepress = null;
            if (WallJumpDetector.ClaimedPress) return;
            var verdict = repressDelay.Frames <= 1 ? CoachVerdict.Good : CoachFeedback.DelayVerdict(repressDelay);
            CoachFeedback.Report("jump-repress", "Air jump repress", verdict,
                verdict == CoachVerdict.Good ? "Jump released and repressed promptly."
                    : "Shorten the gap between releasing and repressing Jump.",
                $"Jump was released for {CoachFeedback.FormatInterval(repressDelay)}");
        }
    }

    internal static void Reset() {
        jumpButton = default;
        releasedAt = apexAt = null;
        pendingRelease = null;
        pendingRepress = null;
        sprintJumpActive = wasRising = false;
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

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnShuttleCockJump))]
    private static void OnShuttleCockJump() {
        try { JumpTimingDetector.OnShuttleCockJump(); } catch (Exception e) { Log.Error(e); }
    }
}
