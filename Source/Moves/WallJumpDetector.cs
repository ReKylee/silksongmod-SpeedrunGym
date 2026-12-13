using System;
using BepInEx.Configuration;
using HarmonyLib;
using SpeedrunGym.Coaching;
using UnityEngine;

namespace SpeedrunGym.Source.Moves;

// Native queue and jump events confirm execution. The game's wall geometry checks
// explain near misses; accepted queue wait is reported separately from input delay.
internal enum QwjBlock {
    NoWalljump,
    TouchingNonSlider,
    CenterRayMissed,
    NonSliderWall,
    WallTooShort,
    DashingDown,
    NoDirection,
}

internal static class WallJumpDetector {
    private const float TooFarStep = 0.05f;
    private const float MaxTooFar = 3f;
    // Beyond these, a press is most likely unrelated to the wall, so it isn't reported.
    private const float EarlyWindowMs = 200f;
    private const float LateWindowMs = 200f;
    private const float WallJumpMaxLatenessMs = 150f;
    private const int WallLayerMask = 8448; // Terrain + layer 13, as in HeroController.IsFacingNearWall
    internal static ConfigEntry<bool> enabled = null!;

    private static CoachTime? possibleSince; // first frame a jump press would have queued a QWJ
    private static CoachTime? lastPossible;
    private static (CoachTime Since, CoachTime Last, CoachTime Closed, QwjBlock Reason)? closedWindow;
    private static CoachTime? contactSince; // first frame of the current wall contact
    private static (CoachTime At, CoachInterval? Late)? queued;
    // Air jump without a QWJ, waiting to see whether a wall comes in range; TooFar is the wall's distance beyond QWJ
    // range at the press, if there was one nearby.
    private static (CoachTime At, float? TooFar)? earlyPress;

    // Per-frame events from the HeroController patches, consumed in LateUpdate.
    private static bool wallJumpedThisFrame;
    private static bool inTryDoWallJumpFromMove;

    // This frame's jump press is a walljump or gets a walljump popup, so other jump popups skip it.
    internal static bool ClaimedPress { get; private set; }

    internal static void BindConfig(ConfigFile config) {
        enabled = TechniqueCatalog.Get("walljump").Enabled;
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!enabled.Value || !TechniqueCoach.CanObserve(hero)) return;

        var now = CoachTime.Now;
        // Informational game polls may set the flag temporarily, then restore it.
        if (!hero.queuedWallJumpInterrupt) queued = null;
        if (hero.cState.onGround) {
            possibleSince = null;
            lastPossible = null;
            closedWindow = null;
            contactSince = null;
            queued = null;
            earlyPress = null;
            return;
        }

        bool touching = hero.cState.touchingWall || hero.cState.wallSliding;
        if (touching) contactSince ??= now;
        else contactSince = null;

        var block = FindQwjBlock(hero);
        if (block is null) {
            possibleSince ??= now;
            lastPossible = now;
            closedWindow = null;
        }
        else {
            if (possibleSince is { } since && lastPossible is { } last) closedWindow = (since, last, now, block.Value);
            possibleSince = null;
            lastPossible = null;
        }
    }

    // Also called by side-effect-free polls that restore the flag afterwards (e.g. CelesteTAS' info panel), so this only
    // timestamps a queue; whether a press actually queued is read from the flag itself.
    internal static void OnTryQueue(HeroController hero, bool wasQueued) {
        if (!enabled.Value || !TechniqueCoach.CanObserve(hero)) return;

        if (!wasQueued && hero.queuedWallJumpInterrupt) {
            var now = CoachTime.Now;
            // Acceptance confirms the queue, but cannot establish when an unobserved window first opened.
            queued = (now, possibleSince is { } since ? now - since : null);
        }
    }

    internal static void OnTryDoWallJumpFromMove(bool entering) => inTryDoWallJumpFromMove = entering;

    internal static void OnWallJump(HeroController hero) {
        if (!enabled.Value || !TechniqueCoach.CanObserve(hero)) return;

        wallJumpedThisFrame = true;
        var now = CoachTime.Now;

        if (inTryDoWallJumpFromMove && queued is var (queuedAt, late)) {
            var verdict = late is { } measured ? CoachFeedback.DelayVerdict("walljump", measured) : CoachVerdict.Observed;
            string detail = late is { } delay ? $"Jump queued {CoachFeedback.FormatInterval(delay)} after the wall came within reach"
                : "The first walljump opportunity was not observed";
            var waited = now - queuedAt;
            if (waited.Frames > 0) detail += $"\nGame queue waited {CoachFeedback.FormatInterval(waited)}";
            string correction = verdict switch {
                CoachVerdict.Good => "Queued walljump confirmed",
                CoachVerdict.Almost => "Press Jump sooner as the wall enters reach.",
                _ => "Queued walljump confirmed",
            };
            Report(verdict, correction, detail,
                late is { } offset ? new CoachMeasurement(CoachMetric.Jump, offset.Milliseconds) : null);
        } else {
            var sincePossible = possibleSince is { } since ? now - since : (CoachInterval?)null;
            var sinceContact = contactSince is { } contact ? now - contact : (CoachInterval?)null;
            if (sincePossible is { } lateness && lateness.Milliseconds < WallJumpMaxLatenessMs) {
                Report(CoachVerdict.Almost, "Queue Jump before touching the wall.",
                    $"Jump {CoachFeedback.FormatInterval(lateness)} after the wall came within reach",
                    new CoachMeasurement(CoachMetric.Jump, lateness.Milliseconds));
            } else if (sinceContact is { } contactDelay && contactDelay.Milliseconds < WallJumpMaxLatenessMs) {
                Report(CoachVerdict.Observed, "Contact walljump confirmed",
                    $"Jump {CoachFeedback.FormatInterval(contactDelay)} after wall contact; an earlier queue opportunity was not observed");
            }
        }

        queued = null;
        possibleSince = null;
        lastPossible = null;
        closedWindow = null;
        contactSince = null;
        earlyPress = null;
    }

    internal static void LateUpdate() {
        ClaimedPress = false;
        if (!enabled.Value || !CoachFeedback.Enabled.Value) return;

        var hero = HeroController.UnsafeInstance;
        var input = InputHandler.SilentInstance;
        if (!hero || input == null || !TechniqueCoach.CanObserve(hero)) {
            Reset();
            return;
        }

        bool pressed = TechniqueCoach.JumpPressedThisFrame;
        if (pressed && !hero.cState.onGround && hero.playerData.hasWalljump) {
            // A queued or performed walljump gets reported when it fires (OnWallJump).
            ClaimedPress = hero.queuedWallJumpInterrupt || wallJumpedThisFrame || ReportMissedQwj(hero, input);
        }

        if (earlyPress is var (pressedAt, tooFar)) {
            var elapsed = CoachTime.Now - pressedAt;
            if (hero.queuedWallJumpInterrupt || wallJumpedThisFrame) {
                earlyPress = null;
            } else if (possibleSince is { } opened && elapsed.Milliseconds <= EarlyWindowMs) {
                // Give the native input buffer its update before treating an early press as a miss.
                Report(CoachVerdict.Missed, "Press Jump later, once the wall is in reach.",
                    $"Jump pressed {CoachFeedback.FormatInterval(opened - pressedAt)} before the observed opportunity",
                    new CoachMeasurement(CoachMetric.Jump, (pressedAt - opened).Milliseconds));
                earlyPress = null;
            } else if (elapsed.Milliseconds > EarlyWindowMs) {
                if (tooFar is { } distance)
                    Report(CoachVerdict.Missed, "Move closer before pressing Jump.", $"Wall was about {distance:0.00} units beyond reach");
                earlyPress = null;
            }
        }

        wallJumpedThisFrame = false;
    }

    // Reports an air jump press that didn't queue a QWJ; false if it isn't reported (yet).
    private static bool ReportMissedQwj(HeroController hero, InputHandler input) {
        var now = CoachTime.Now;
        var block = FindQwjBlock(hero);
        if (possibleSince is not null && block != QwjBlock.NoDirection) {
            earlyPress = null;
            bool frozenInput = Mathf.Abs(hero.move_input) <= Mathf.Epsilon
                && Mathf.Abs(HeldDirection(input)) > Mathf.Epsilon;
            Report(CoachVerdict.Observed, "Jump did not queue",
                frozenInput ? "Movement was held, but the game had not accepted it yet" : "The input was used by another action");
        }
        else if (block == QwjBlock.NoDirection) {
            earlyPress = null;
            Report(CoachVerdict.Missed, "Hold a direction when pressing Jump.");
        }
        else if (closedWindow is var (since, last, closed, reason) && (now - closed).Milliseconds <= LateWindowMs) {
            earlyPress = null;
            // Visible in the walljump debug rays, so not repeated.
            string shownReason = reason is QwjBlock.CenterRayMissed or QwjBlock.NonSliderWall
                ? ""
                : $", {Describe(reason)}";
            Report(CoachVerdict.Missed, "Press Jump earlier, before leaving walljump reach.",
                $"Jump {CoachFeedback.FormatInterval(now - closed)} after the window closed{shownReason}",
                new CoachMeasurement(CoachMetric.Jump, (now - closed).Milliseconds));
        }
        else if (block is QwjBlock.TouchingNonSlider or QwjBlock.NonSliderWall or QwjBlock.WallTooShort or QwjBlock.DashingDown) {
            earlyPress = null;
            string correction = block == QwjBlock.DashingDown
                ? "Downward dash blocked the queue"
                : "This surface blocks the walljump queue";
            Report(CoachVerdict.Observed, correction, Describe(block.Value));
        }
        else {
            // Reported later, once a wall comes in range or the early window runs out.
            earlyPress = (now, WallDistanceBeyondRange(hero));
            return false;
        }

        return true;
    }

    internal static void Reset() {
        possibleSince = null;
        lastPossible = null;
        closedWindow = null;
        contactSince = null;
        queued = null;
        earlyPress = null;
        wallJumpedThisFrame = false;
        inTryDoWallJumpFromMove = false;
        ClaimedPress = false;
    }

    private static void Report(CoachVerdict verdict, string correction, string? detail = null, CoachMeasurement? measurement = null) =>
        CoachFeedback.Report("walljump", "Queued walljump", verdict, correction, detail, measurement);

    // Why TryQueueWallJumpInterrupt would fail right now, or null if it would queue, following IsFacingNearWall's checks
    // to name the failing one. CanChainWallJumps is evaluated with the held direction: move_input is frozen while the
    // hero doesn't accept input, and RegainControl refreshes it before re-evaluating a queued jump.
    private static QwjBlock? FindQwjBlock(HeroController hero) {
        if (!hero.playerData.hasWalljump) return QwjBlock.NoWalljump;
        if (hero.cState.touchingNonSlider) return QwjBlock.TouchingNonSlider;

        float range = hero.WALLJUMP_BROLLY_RAY_LENGTH;
        var direction = hero.cState.facingRight ? Vector2.right : Vector2.left;
        if (!Helper.IsRayHittingNoTriggers(hero.transform.position, direction, range, WallLayerMask, out var hit))
            return QwjBlock.CenterRayMissed;
        if (NonSlider.TryGetNonSlider(hit.collider, out var nonSlider) && nonSlider.IsActive)
            return QwjBlock.NonSliderWall;
        if (!hero.IsFacingNearWall(hero.cState.facingRight, range, Color.green)) return QwjBlock.WallTooShort;

        if (hero.dashingDown) return QwjBlock.DashingDown;
        bool chained = hero.wallLocked || hero.wallJumpChainStepsLeft > 0;
        if (!chained && Mathf.Abs(HeldDirection(InputHandler.SilentInstance)) <= Mathf.Epsilon)
            return QwjBlock.NoDirection;

        return null;
    }

    private static string Describe(QwjBlock block) => block switch {
        QwjBlock.NoWalljump => "no walljump",
        QwjBlock.TouchingNonSlider => "touching a surface that blocks wall sliding",
        QwjBlock.CenterRayMissed => "wall out of reach",
        QwjBlock.NonSliderWall => "wall does not allow sliding",
        QwjBlock.WallTooShort => "wall too short",
        QwjBlock.DashingDown => "dashing down",
        QwjBlock.NoDirection => "no direction",
        _ => throw new ArgumentOutOfRangeException(nameof(block), block, null),
    };

    // How far beyond WALLJUMP_BROLLY_RAY_LENGTH the wall in front is, if within MaxTooFar.
    private static float? WallDistanceBeyondRange(HeroController hero) {
        float range = hero.WALLJUMP_BROLLY_RAY_LENGTH;
        var direction = hero.cState.facingRight ? Vector2.right : Vector2.left;
        if (!Helper.IsRayHittingNoTriggers(hero.transform.position, direction, range + MaxTooFar,
                WallLayerMask, out var hit)) return null;
        if (NonSlider.TryGetNonSlider(hit.collider, out var nonSlider) && nonSlider.IsActive) return null;
        for (float extra = TooFarStep; extra <= MaxTooFar; extra += TooFarStep) {
            if (hero.IsFacingNearWall(hero.cState.facingRight, range + extra, Color.green)) return extra;
        }

        return null;
    }

    private static float HeldDirection(InputHandler? input) =>
        input != null ? input.inputActions.MoveVector.Vector.x : 0f;
}

[HarmonyPatch]
internal static class WallJumpPatches {
    [HarmonyPrefix]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TryQueueWallJumpInterrupt))]
    private static void TryQueuePrefix(HeroController __instance, out bool __state) {
        __state = false;
        try {
            __state = __instance.queuedWallJumpInterrupt;
        } catch (Exception e) {
            Log.Error(e);
        }
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TryQueueWallJumpInterrupt))]
    private static void TryQueuePostfix(HeroController __instance, bool __state) {
        try {
            WallJumpDetector.OnTryQueue(__instance, __state);
        } catch (Exception e) {
            Log.Error(e);
        }
    }

    [HarmonyPrefix]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TryDoWallJumpFromMove))]
    private static void TryDoWallJumpFromMovePrefix() => WallJumpDetector.OnTryDoWallJumpFromMove(true);

    // Harmonize 1.0.6 does not recognize HarmonyX finalizers.
#pragma warning disable HARMONIZE004
    [HarmonyFinalizer]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TryDoWallJumpFromMove))]
    private static void TryDoWallJumpFromMoveFinalizer() => WallJumpDetector.OnTryDoWallJumpFromMove(false);
#pragma warning restore HARMONIZE004

    [HarmonyPostfix]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.DoWallJump))]
    private static void DoWallJump(HeroController __instance) {
        try {
            WallJumpDetector.OnWallJump(__instance);
        } catch (Exception e) {
            Log.Error(e);
        }
    }
}
