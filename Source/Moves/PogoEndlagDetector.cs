using System;
using BepInEx.Configuration;
using GlobalEnums;
using HarmonyLib;
using SpeedrunGym.Coaching;

namespace SpeedrunGym.Source.Moves;

internal static class PogoEndlagDetector {
    private const double FollowUpWindowMs = 350;
    internal static ConfigEntry<bool> enabled = null!;

    private static bool active;
    private static bool resolved;
    private static bool cancelledRecovery;
    private static bool releasedDirection;
    private static CoachTime startedAt;
    private static CoachTime? lastInputAt;
    private static CoachTime? repressedAt;
    private static CoachTime? landedAt;
    private static CoachTime? jumpedAt;
    private static ActionWindow jumpWindow;
    private static CoachInterval? jumpDelay;

    internal static void BindConfig(ConfigFile config) {
        enabled = config.Bind("Coaching - Movement", "Neutral pogos", false,
            "Coach the neutral landing cancel, movement repress and next jump. Sprint pogo dashes have their own drill.");
    }

    internal static void OnDownAttack(HeroController hero) {
        if (!enabled.Value || !TechniqueCoach.CanObserve(hero)
            || hero.Config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike
            || hero.cState.shuttleCock) return;
        Reset();
        active = true;
        startedAt = CoachTime.Now;
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!active || !enabled.Value) return;
        var now = CoachTime.Now;
        float direction = hero.inputHandler.inputActions.MoveVector.Vector.x;
        if (direction == 0) {
            releasedDirection = true;
            if (!resolved) repressedAt = null;
        }
        else if (releasedDirection) repressedAt ??= now;
        lastInputAt = now;
        if (resolved && cancelledRecovery && jumpedAt is null)
            jumpWindow.Observe(now, hero.CanJump(), hero.jumpQueuing);
    }

    internal static void OnUpdateState(ActorStates state) {
        if (!active || resolved || !enabled.Value) return;
        var hero = HeroController.UnsafeInstance;
        if (!TechniqueCoach.CanObserve(hero) || !(hero.cState.downSpiking || hero.cState.downSpikeRecovery)) return;
        if (state != ActorStates.idle && state != ActorStates.running) return;

        var now = CoachTime.Now;
        resolved = true;
        landedAt = now;
        cancelledRecovery = state == ActorStates.idle;
        if (cancelledRecovery) {
            if (repressedAt is { } early && early.Seconds < now.Seconds) repressedAt = null;
            jumpWindow.Begin(now, hero.CanJump());
            return;
        }

        string correction = repressedAt is not null ? "Keep movement neutral until the landing, then repress."
            : "Release Left and Right before the pogo reaches the floor.";
        string? detail = repressedAt is { } repress ? $"Direction repressed {CoachFeedback.FormatInterval(now - repress)} before the landing"
            : lastInputAt is { } sample ? $"Movement was held on the last sample before landing ({CoachFeedback.FormatInterval(now - sample)})"
            : null;
        CoachFeedback.Report("neutral-pogo", "Neutral pogo", CoachVerdict.Missed, correction, detail);
        Reset();
    }

    internal static void OnJump() {
        if (!active || !resolved || !cancelledRecovery || jumpedAt is not null) return;
        jumpedAt = CoachTime.Now;
        jumpDelay = jumpWindow.Complete(jumpedAt.Value);
    }

    internal static void OnJumpEligibility(bool available) {
        if (active && resolved && cancelledRecovery && jumpedAt is null)
            jumpWindow.ObserveAvailability(CoachTime.Now, available);
    }

    internal static void LateUpdate() {
        if (!active || !enabled.Value) return;
        var hero = HeroController.UnsafeInstance;
        if (!TechniqueCoach.CanObserve(hero) || hero.cState.dashing) {
            Reset();
            return;
        }

        var now = CoachTime.Now;
        if (!resolved) {
            if ((now - startedAt).Milliseconds > 1500 || hero.cState.downSpikeBouncing) Reset();
            return;
        }
        if (landedAt is not { } landing) return;
        bool timedOut = (now - landing).Milliseconds >= FollowUpWindowMs;
        bool repressed = repressedAt is { } press && press.Seconds >= landing.Seconds;
        if ((!repressed || jumpedAt is null) && !timedOut) return;

        if (!repressed || jumpedAt is null) {
            CoachFeedback.Report("neutral-pogo", "Neutral pogo", CoachVerdict.Almost,
                !repressed ? "The landing cancel worked. Repress movement to keep moving."
                    : "The landing cancel worked. Buffer Jump for the next pogo.");
        } else if (jumpDelay is { } jump && repressedAt is { } movement) {
            var repress = movement - landing;
            var slower = repress.Milliseconds > jump.Milliseconds ? repress : jump;
            var verdict = CoachFeedback.DelayVerdict(slower);
            string correction = verdict == CoachVerdict.Good ? "Neutral landing and follow-up registered promptly."
                : repress.Milliseconds > jump.Milliseconds ? "Repress movement sooner after the neutral landing."
                : "Buffer Jump sooner after the landing cancel.";
            CoachFeedback.Report("neutral-pogo", "Neutral pogo", verdict, correction,
                $"Movement {CoachFeedback.FormatInterval(repress)} after landing\n{CoachFeedback.FormatDelay("Jump", jump)}");
        } else {
            CoachFeedback.Report("neutral-pogo", "Neutral pogo", CoachVerdict.Observed,
                "Neutral landing, movement and jump registered.", "The earliest jump opportunity was not observed");
        }
        Reset();
    }

    internal static void Reset() {
        active = resolved = cancelledRecovery = releasedDirection = false;
        lastInputAt = repressedAt = landedAt = jumpedAt = null;
        jumpWindow = default;
        jumpDelay = null;
    }
}

[HarmonyPatch]
internal static class PogoEndlagPatches {
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void DownAttack(HeroController __instance) {
        try { PogoEndlagDetector.OnDownAttack(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroAnimationController), nameof(HeroAnimationController.UpdateState))]
    private static void UpdateState(ActorStates newState) {
        try { PogoEndlagDetector.OnUpdateState(newState); } catch (Exception e) { Log.Error(e); }
    }
}
