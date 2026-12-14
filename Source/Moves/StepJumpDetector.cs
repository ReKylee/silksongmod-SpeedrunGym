using System;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace SpeedrunGym.Source.Moves;

internal static class StepJumpDetector {
    private enum StepjumpPhase {
        Idle,
        Measuring,
        AwaitingRepress,
    }

    private enum ToastMode {
        EveryJump,
        OnlyStepjump,
        WarnNonStepjump,
    }

    private const string Section = "Step Jump";
    internal static ConfigEntry<bool> enabled = null!;
    private static ConfigEntry<ToastMode> toastMode = null!;

    private static readonly Color GoodColor = new(0.4f, 1f, 0.4f);
    private static readonly Color FailColor = new(1f, 0.3f, 0.4f);

    private static StepjumpPhase phase;
    private static bool repressed;
    private static float startHeight;
    private static float peakHeight;

    internal static void BindConfig(ConfigFile config) {
        enabled = config.Bind(Section, "Enabled", false, "Show step jump height popups");
        toastMode = config.Bind(Section, "Show", ToastMode.OnlyStepjump, "Show the popup on every jump, only on step jumps, or a warning on jumps that aren't step jumps");
    }

    internal static void Reset() {
        phase = StepjumpPhase.Idle;
    }

    internal static void OnHeroJumped() {
        if (!enabled.Value) return;

        if (phase == StepjumpPhase.AwaitingRepress) {
            // the coyote re-jump: keep the original start, let it extend the same measurement
            phase = StepjumpPhase.Measuring;
            repressed = true;
            return;
        }

        startHeight = HeroController.instance.rb2d.position.y;
        peakHeight = float.NegativeInfinity;
        repressed = false;
        phase = StepjumpPhase.Measuring;
    }

    private static void Report() {
        const float baseHeight = 5.483998f;
        var extraHeight = peakHeight - startHeight - baseHeight;
        bool stepjump = Mathf.Round(extraHeight * 1000) > 0;
        var message = $"extra height={extraHeight:F3}{(repressed ? " repress" : "")}";

        switch (toastMode.Value) {
            case ToastMode.EveryJump:
                HeroToast(message, GoodColor);
                break;
            case ToastMode.OnlyStepjump:
                if (stepjump) HeroToast(message, GoodColor);
                break;
            case ToastMode.WarnNonStepjump:
                if (!stepjump) HeroToast("no stepjump", FailColor);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(toastMode), toastMode.Value, null);
        }
    }

    internal static void LateUpdate() {
        if (!enabled.Value) return;

        var hero = HeroController.UnsafeInstance;
        if (!hero || phase == StepjumpPhase.Idle) return;

        peakHeight = Mathf.Max(peakHeight, hero.rb2d.position.y);

        if (phase == StepjumpPhase.Measuring && !hero.cState.jumping && !hero.cState.onGround
            && hero.rb2d.linearVelocity.y > 0f) {
            phase = StepjumpPhase.AwaitingRepress;
        }

        if (hero.cState.falling && !hero.cState.jumping && hero.ledgeBufferSteps <= 0) {
            Report();
            phase = StepjumpPhase.Idle;
        }
    }
}

[HarmonyPatch]
internal static class StepJumpPatches {
    [HarmonyPostfix]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroJump), [typeof(bool)])]
    private static void HeroControllerJump() {
        try {
            StepJumpDetector.OnHeroJumped();
        } catch (Exception e) {
            Log.Error(e);
        }
    }
}
