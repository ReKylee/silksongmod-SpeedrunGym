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
    private static bool pendingNeutralAttack;
    private static bool resolved;
    private static bool cancelledRecovery;
    private static NeutralPogoInputs movementInputs;
    private static CoachTime startedAt;
    private static PogoPhaseTimer phaseTimer;
    private static double phaseDuration;
    private static CoachTime? phaseEndedAt;
    private static bool fullPhaseCompleted;
    private static double? remainingAtFinish;
    private static double? landingOffsetMs;
    private static bool neededLandingCancel;
    private static CoachTime? lastInputAt;
    private static CoachTime? landedAt;
    private static CoachTime? jumpedAt;
    private static ActionWindow jumpWindow;
    private static CoachInterval? jumpDelay;

    internal static void BindConfig(ConfigFile config) {
        enabled = TechniqueCatalog.Get("neutral-pogo").Enabled;
    }

    internal static void OnDownspike(HeroController hero) {
        if (!enabled.Value || !TechniqueCoach.CanObserve(hero)
            || hero.Config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike
            || !pendingNeutralAttack || !hero.cState.downSpiking) return;
        Reset();
        active = true;
        startedAt = CoachTime.Now;
        phaseDuration = hero.Config.DownSpikeTime;
        phaseTimer.Observe(hero.downSpikeTimer, phaseDuration);
        movementInputs.Observe(hero.inputHandler.inputActions.MoveVector.Vector.x == 0, startedAt, false);
    }

    internal static void BeforeDownAttack(HeroController hero) {
        pendingNeutralAttack = enabled.Value && TechniqueCoach.CanObserve(hero)
            && hero.Config.DownSlashType == HeroControllerConfig.DownSlashTypes.DownSpike
            && !hero.cState.shuttleCock;
    }

    internal static void AfterDownAttack(HeroController hero) {
        if (!hero.cState.downSpikeAntic && !hero.cState.downSpiking) pendingNeutralAttack = false;
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!active || !enabled.Value) return;
        var now = CoachTime.Now;
        if (phaseEndedAt is null) phaseTimer.Observe(hero.downSpikeTimer, phaseDuration);
        float direction = hero.inputHandler.inputActions.MoveVector.Vector.x;
        movementInputs.Observe(direction == 0, now, resolved && cancelledRecovery);
        lastInputAt = now;
        if (resolved && cancelledRecovery && jumpedAt is null)
            jumpWindow.Observe(now, hero.CanJump(), hero.jumpQueuing);
    }

    internal static void OnUpdateState(HeroAnimationController animation, ActorStates state) {
        if (!active || resolved || !enabled.Value) return;
        var hero = HeroController.UnsafeInstance;
        if (!TechniqueCoach.CanObserve(hero) || animation.heroCtrl != hero
            || !(hero.cState.downSpiking || hero.cState.downSpikeRecovery)) return;
        if (state != ActorStates.idle && state != ActorStates.running) return;

        neededLandingCancel = true;
        ResolveLanding(hero, state == ActorStates.idle);
    }

    internal static void OnPogoFinished(HeroController hero) {
        if (!active || phaseEndedAt is not null || !TechniqueCoach.CanObserve(hero)) return;
        phaseEndedAt = CoachTime.Now;
        phaseTimer.Observe(hero.downSpikeTimer, phaseDuration);
        remainingAtFinish = phaseTimer.RemainingSeconds;
        fullPhaseCompleted = phaseTimer.Completed;
    }

    internal static void OnGrounded(HeroController hero) {
        if (!active || resolved || !TechniqueCoach.CanObserve(hero) || !hero.cState.onGround) return;
        landedAt ??= CoachTime.Now;
        ObserveLandingAlignment(hero);
        // A full pogo can end just before ground contact, so no downspike animation
        // state remains for the older neutral-cancel hook to observe.
        if (fullPhaseCompleted) ResolveLanding(hero, true);
    }

    private static void ResolveLanding(HeroController hero, bool recoveryCancelled) {
        var now = CoachTime.Now;
        resolved = true;
        landedAt ??= now;
        ObserveLandingAlignment(hero);
        cancelledRecovery = recoveryCancelled;
        if (cancelledRecovery) {
            movementInputs.ConfirmLandingReady(now);
            jumpWindow.Begin(now, hero.CanJump());
            return;
        }

        string correction = movementInputs.PressedAt is not null ? "Keep movement neutral until the landing, then repress."
            : "Release Left and Right before the pogo reaches the floor.";
        string? detail = movementInputs.PressedAt is { } repress ? $"Direction repressed {CoachFeedback.FormatInterval(now - repress)} before the landing"
            : lastInputAt is { } sample ? $"Movement was held on the last sample before landing ({CoachFeedback.FormatInterval(now - sample)})"
            : null;
        CoachFeedback.Report("neutral-pogo", "Neutral pogo", CoachVerdict.Missed, correction, detail,
            movementInputs.PressedAt is { } earlyPress
                ? new CoachMeasurement(CoachMetric.Direction, -(now - earlyPress).Milliseconds) : null,
            "Release movement");
        Reset();
    }

    private static void ObserveLandingAlignment(HeroController hero) {
        if (landingOffsetMs is not null || landedAt is not { } landing) return;
        if (fullPhaseCompleted && phaseEndedAt is { } ended) {
            landingOffsetMs = Math.Max(0, (landing - ended).Milliseconds);
            return;
        }
        if (phaseEndedAt is null) phaseTimer.Observe(hero.downSpikeTimer, phaseDuration);
        var remaining = remainingAtFinish ?? phaseTimer.RemainingSeconds;
        if (remaining is { } timeLeft) landingOffsetMs = -Math.Max(0, timeLeft) * 1000;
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
            if (hero.cState.onGround) OnGrounded(hero);
            if ((now - startedAt).Milliseconds > 1500 || hero.cState.downSpikeBouncing) Reset();
            if (!resolved) return;
        }
        if (landedAt is not { } landing) return;
        bool timedOut = (now - landing).Milliseconds >= FollowUpWindowMs;
        bool repressed = movementInputs.PressedAt is { } press && press.Seconds >= landing.Seconds;
        if ((!repressed || jumpedAt is null) && !timedOut) return;
        CoachMeasurement? heightMeasurement = landingOffsetMs is { } alignment
            ? new CoachMeasurement(CoachMetric.HeightAlignment, alignment) : null;
        CoachMeasurement? movementMeasurement = repressed && movementInputs.AddedDelay is { } directionDelay
            ? new CoachMeasurement(CoachMetric.Direction, directionDelay.Milliseconds) : null;
        CoachMeasurement? jumpMeasurement = jumpDelay is { } jumpTiming
            ? new CoachMeasurement(CoachMetric.Jump, jumpTiming.Milliseconds) : null;

        if (!repressed || jumpedAt is null) {
            CoachFeedback.Report("neutral-pogo", "Neutral pogo", CoachVerdict.Almost,
                !repressed ? "Repress movement after landing to keep moving."
                    : "Buffer Jump for the next pogo after landing.",
                LandingDetail(), heightMeasurement, !repressed ? "Move again" : "Buffer Jump",
                secondaryMeasurement: movementMeasurement,
                tertiaryMeasurement: jumpMeasurement);
        } else if (landingOffsetMs is { } heightOffset
            && !new CoachMeasurement(CoachMetric.HeightAlignment, heightOffset)
                .IsWithin(TechniqueCatalog.Get("neutral-pogo").MarginMs.Value)) {
            CoachFeedback.Report("neutral-pogo", "Neutral pogo", CoachVerdict.Almost,
                heightOffset < 0 ? "Start the pogo higher so it uses its full travel before landing."
                    : "Start the pogo lower so it finishes as Hornet lands.",
                LandingDetail(), heightMeasurement,
                heightOffset < 0 ? "Pogo higher" : "Pogo lower",
                secondaryMeasurement: movementMeasurement, tertiaryMeasurement: jumpMeasurement);
        } else if (jumpDelay is { } jump && movementInputs.PressedAt is { } movement
            && movementInputs.AddedDelay is { } repress) {
            var landingGap = movement - landing;
            var slower = repress.Milliseconds > jump.Milliseconds ? repress : jump;
            var verdict = landingOffsetMs is null ? CoachVerdict.Observed
                : CoachFeedback.DelayVerdict("neutral-pogo", slower);
            string correction = verdict == CoachVerdict.Observed ? "Landing and follow-up registered. Pogo duration could not be confirmed."
                : verdict == CoachVerdict.Good ? "Pogo duration, landing and follow-up aligned."
                : repress.Milliseconds > jump.Milliseconds ? "Repress movement sooner after the neutral landing."
                : "Buffer Jump sooner after the landing cancel.";
            CoachFeedback.Report("neutral-pogo", "Neutral pogo", verdict, correction,
                $"Movement {CoachFeedback.FormatInterval(landingGap)} after landing; {CoachFeedback.FormatDelay("movement", repress)}\n{CoachFeedback.FormatDelay("Jump", jump)}\n{LandingDetail()}",
                heightMeasurement, verdict == CoachVerdict.Good ? "Pogo aligned"
                    : verdict == CoachVerdict.Observed ? "Landed"
                    : repress.Milliseconds > jump.Milliseconds ? "Move sooner" : "Jump sooner",
                secondaryMeasurement: movementMeasurement, tertiaryMeasurement: jumpMeasurement);
        } else {
            CoachFeedback.Report("neutral-pogo", "Neutral pogo", CoachVerdict.Observed,
                neededLandingCancel ? "Neutral landing, movement and jump registered." : "Pogo landing, movement and jump registered.",
                "One of the first input opportunities was not observed", heightMeasurement, "Landed",
                secondaryMeasurement: movementMeasurement, tertiaryMeasurement: jumpMeasurement);
        }
        Reset();
    }

    private static string LandingDetail() => landingOffsetMs switch {
        < -0.01 => $"Pogo phase remaining at landing: {-landingOffsetMs.Value:0} ms",
        > 0.01 => $"Pogo finished {landingOffsetMs.Value:0} ms before landing",
        not null => "Pogo phase and landing aligned on the observed update",
        _ => "Pogo phase timing was not observed",
    };

    internal static void Reset() {
        active = resolved = cancelledRecovery = pendingNeutralAttack = false;
        movementInputs = default;
        lastInputAt = landedAt = jumpedAt = null;
        jumpWindow = default;
        jumpDelay = null;
        phaseEndedAt = null;
        remainingAtFinish = landingOffsetMs = null;
        fullPhaseCompleted = neededLandingCancel = false;
        phaseTimer = default;
    }
}

[HarmonyPatch]
internal static class PogoEndlagPatches {
    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void BeforeDownAttack(HeroController __instance) {
        try { PogoEndlagDetector.BeforeDownAttack(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void AfterDownAttack(HeroController __instance) {
        try { PogoEndlagDetector.AfterDownAttack(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Downspike))]
    private static void UpdateDownspike(HeroController __instance) {
        try { PogoEndlagDetector.OnDownspike(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(Downspike), nameof(Downspike.StartSlash))]
    private static void StartPogo(Downspike __instance) {
        try {
            var hero = HeroController.UnsafeInstance;
            if (hero && __instance == hero.currentDownspike) PogoEndlagDetector.OnDownspike(hero);
        } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroAnimationController), nameof(HeroAnimationController.UpdateState))]
    private static void UpdateState(HeroAnimationController __instance, ActorStates newState) {
        try { PogoEndlagDetector.OnUpdateState(__instance, newState); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), typeof(bool))]
    private static void FinishDownspike(HeroController __instance) {
        try { PogoEndlagDetector.OnPogoFinished(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), new Type[0])]
    private static void FinishDownspikeDefault(HeroController __instance) {
        try { PogoEndlagDetector.OnPogoFinished(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.BackOnGround), typeof(bool))]
    private static void BackOnGround(HeroController __instance) {
        try { PogoEndlagDetector.OnGrounded(__instance); } catch (Exception e) { Log.Error(e); }
    }
}
