using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.Moves;
using SpeedrunGym.Source.WorldToasts;

namespace SpeedrunGym.Source;

public partial class SpeedrunGymPlugin {
    private void BuildPracticeMenuContent() {
        BuildCoachingTab();
        BuildPracticeTab();
        BuildFeedbackTab();
        BuildControlsTab();
    }

    private void BuildCoachingTab() {
        var tab = practiceMenu.AddTab("Coaching",
            "Choose the techniques you want feedback on. Pogo dashes are enabled by default.");
        practiceMenu.AddToggle(tab, "Enable coaching",
            "Pause technique feedback without changing which drills are selected.", CoachFeedback.Enabled);
        practiceMenu.AddButton(tab, "Enable all techniques", () => SetAllTechniques(true));
        practiceMenu.AddButton(tab, "Disable all techniques", () => SetAllTechniques(false));
        practiceMenu.AddButton(tab, "Reset current attempt", ResetCoaching);

        practiceMenu.AddSection(tab, "Movement", "Timing, wall approaches and movement transitions.");
        practiceMenu.AddToggle(tab, "Pogo dashes",
            "Check sprint jump, Sprint release, down attack and Sprint restart.", TechniqueCoach.PogoDashes);
        practiceMenu.AddToggle(tab, "Jump dashes",
            "Time an air dash after a jump, including both actions in the same update.", TechniqueCoach.JumpDashes);
        practiceMenu.AddToggle(tab, "Stepjumps and lazyman jumps",
            "Check the buffered Jump, release and repress sequence, then report the resulting height.", TechniqueCoach.StepJumps);
        practiceMenu.AddToggle(tab, "Coyote jumps",
            "Confirm ground jumps that execute after leaving a ledge.", TechniqueCoach.CoyoteJumps);
        practiceMenu.AddToggle(tab, "Neutral pogo landings",
            "Check neutral input at landing, direction repress and the follow-up jump.", PogoEndlagDetector.enabled);
        practiceMenu.AddToggle(tab, "Queued walljumps",
            "Check wall reach, direction and the accepted jump queue.", WallJumpDetector.enabled);
        practiceMenu.AddToggle(tab, "Dash vaults",
            "Check vault lift, ledge clearance and missed approaches.", VaultDetector.enabled);
        practiceMenu.AddToggle(tab, "Dash-bind stalls",
            "Observe an airborne bind after an air dash and the time between them.", AdvancedTechniqueDetector.DashBinds);
        practiceMenu.AddToggle(tab, "Down-dash glides",
            "Confirm a pogo hit followed by an actual downward dash.", AdvancedTechniqueDetector.DownDashGlides);
        practiceMenu.AddToggle(tab, "Clawline chains",
            "Follow Clawline into a dash or a down-dash needle attack.", AdvancedTechniqueDetector.ClawlineChains);
        practiceMenu.AddToggle(tab, "Brew movement",
            "Recognize Flea Brew completed in the air.", AdvancedTechniqueDetector.ToolTransitions);

        practiceMenu.AddSection(tab, "Combat", "Damage confirms hits. Ungraded sequences appear as Observed.");
        practiceMenu.AddToggle(tab, "Needle dash resets",
            "Time the next needle attack after the game's dash cooldown reset.", TechniqueCoach.NeedleDashResets);
        practiceMenu.AddToggle(tab, "Spear cancels",
            "Observe landing and turnaround spears, shortened returns and target damage.", AdvancedTechniqueDetector.SpearCancels);
        practiceMenu.AddToggle(tab, "Pogo dash follow-ups",
            "Check pogo protection and a turnaround needle attack after the dash.", AdvancedTechniqueDetector.PogoDashSlashes);
        practiceMenu.AddToggle(tab, "Dash attack dashing",
            "Time the next dash after a dash attack.", AdvancedTechniqueDetector.DashAttackChains);
        practiceMenu.AddToggle(tab, "Sawtooth Circlet",
            "Check float and double-jump activations, pogo combinations and repeated hits.", SawtoothDetector.Enabled);
        practiceMenu.AddToggle(tab, "Silk capacity",
            "Show when a full spool prevents silk collection.", SilkWasteDetector.enabled);

        practiceMenu.AddSection(tab, "Input timing");
        practiceMenu.AddToggle(tab, "Air jump repress",
            "Measure the release and repress used for air movement.", JumpTimingDetector.repress);
        practiceMenu.AddToggle(tab, "Sprint jump height",
            "Compare Jump release with the observed peak for full-height practice.", JumpTimingDetector.sprintjumpRelease);
    }

    private void BuildPracticeTab() {
        var tab = practiceMenu.AddTab("Practice", "Set up repeatable attempts in a loaded save.");
        practiceMenu.AddSection(tab, "Training dummy", "Spawn a neutralized Grand Reed beside Hornet.");
        practiceMenu.AddButton(tab, "Spawn training dummy", trainingDummy.Spawn, closeOnClick: true);
        practiceMenu.AddButton(tab, "Remove training dummies", trainingDummy.DespawnAll);
        practiceMenu.AddChoice(tab, "Contact damage", "Hit effects keeps the hit reaction without health loss.",
            TrainingDummy.ContactDamage,
            ["Off", "Hit effects", "Normal damage"],
            [DummyContactDamage.Off, DummyContactDamage.EffectOnly, DummyContactDamage.Damage]);
        practiceMenu.AddToggle(tab, "Dummy knockback", "Let attacks push the dummy.", TrainingDummy.TakeKnockback);

        practiceMenu.AddSection(tab, "Craw timing", "Make the first Greymoor craw's dive timing repeatable.");
        practiceMenu.AddChoice(tab, "Dive timing", "Choose when the craw dives during its flap cycle.",
            ForceCrawPogo.ModeSetting,
            ["Normal", "First flap", "One extra flap", "Two extra flaps"],
            [ForceCrawPogo.Mode.Normal, ForceCrawPogo.Mode.Early, ForceCrawPogo.Mode.Late1, ForceCrawPogo.Mode.Late2]);

        practiceMenu.AddSection(tab, "Waiting", "Advance supported cutscenes, dialogue and waits.");
        practiceMenu.AddButton(tab, "Skip current wait", SkipWait.SkipWaitFeature.RequestSkip, closeOnClick: true);

        practiceMenu.AddSection(tab, "Enemy visibility");
        practiceMenu.AddToggle(tab, "Tint unhittable enemies",
            "Mark enemies while their current state prevents a hit.", UnhittableTint.Enabled);
        practiceMenu.AddColor(tab, "Unhittable tint", "Choose the tint color and its strength.", UnhittableTint.TintColor);
    }

    private void BuildFeedbackTab() {
        var tab = practiceMenu.AddTab("Feedback", "Control which cards appear and how timing is graded.");
        practiceMenu.AddSection(tab, "Verdicts");
        practiceMenu.AddToggle(tab, "Show good attempts",
            "Include attempts that meet the measured timing or outcome.", CoachFeedback.ShowGood);
        practiceMenu.AddToggle(tab, "Show observed sequences",
            "Include useful results whose optimum cannot be established.", CoachFeedback.ShowObserved);

        practiceMenu.AddSection(tab, "Timing");
        var toleranceRange = (AcceptableValueRange<float>)CoachFeedback.GoodWindowMs.Description.AcceptableValues;
        practiceMenu.AddSlider(tab, "Good timing tolerance",
            "Maximum delay after the first observed opportunity for a Good grade. This does not change game input.",
            CoachFeedback.GoodWindowMs, toleranceRange.MinValue, toleranceRange.MaxValue, "ms");
        practiceMenu.AddToggle(tab, "Show timing details", "Include early or late timing below the correction.", CoachFeedback.ShowTiming);
        practiceMenu.AddToggle(tab, "Show frame counts", "Include observed rendered frames alongside milliseconds.", CoachFeedback.ShowFrames);

        practiceMenu.AddSection(tab, "Feedback cards");
        practiceMenu.AddChoice(tab, "Position", "Keep feedback in a corner or place it beside Hornet.",
            toastPlacement, ["Top right", "Beside Hornet"], [ToastPlacement.TopRight, ToastPlacement.NearHero]);
        var durationRange = (AcceptableValueRange<float>)toastDuration.Description.AcceptableValues;
        practiceMenu.AddSlider(tab, "Display time", "How long a card remains visible, including its fade.",
            toastDuration, durationRange.MinValue, durationRange.MaxValue, "s");
        practiceMenu.AddButton(tab, "Clear feedback", WorldToastManager.ClearAll);
    }

    private void BuildControlsTab() {
        var tab = practiceMenu.AddTab("Controls", "Set shortcuts for the menu and practice actions.");
        practiceMenu.AddSection(tab, "Menu");
        practiceMenu.AddShortcut(tab, "Open Speedrun Gym", "Open or close this menu. Default: Left Ctrl + G.", menuShortcut, allowClear: false);

        practiceMenu.AddSection(tab, "Practice shortcuts", "Unbound shortcuts stay inactive until you assign them.");
        practiceMenu.AddShortcut(tab, "Spawn training dummy", "Spawn a dummy beside Hornet.", trainingDummy.SpawnShortcut);
        practiceMenu.AddShortcut(tab, "Remove training dummies", "Remove all spawned training dummies.", trainingDummy.ClearShortcut);
        practiceMenu.AddShortcut(tab, "Skip current wait", "Hold to continue skipping. A roar needs a fresh press.", SkipWait.SkipWaitFeature.Shortcut);
    }

    private void SetAllTechniques(bool enabled) {
        bool saveOnSet = Config.SaveOnConfigSet;
        Config.SaveOnConfigSet = false;
        try {
            if (enabled) CoachFeedback.Enabled.Value = true;
            TechniqueCoach.PogoDashes.Value = enabled;
            TechniqueCoach.JumpDashes.Value = enabled;
            TechniqueCoach.NeedleDashResets.Value = enabled;
            TechniqueCoach.StepJumps.Value = enabled;
            TechniqueCoach.CoyoteJumps.Value = enabled;
            PogoEndlagDetector.enabled.Value = enabled;
            WallJumpDetector.enabled.Value = enabled;
            VaultDetector.enabled.Value = enabled;
            AdvancedTechniqueDetector.DashBinds.Value = enabled;
            AdvancedTechniqueDetector.DownDashGlides.Value = enabled;
            AdvancedTechniqueDetector.ClawlineChains.Value = enabled;
            AdvancedTechniqueDetector.ToolTransitions.Value = enabled;
            AdvancedTechniqueDetector.SpearCancels.Value = enabled;
            AdvancedTechniqueDetector.PogoDashSlashes.Value = enabled;
            AdvancedTechniqueDetector.DashAttackChains.Value = enabled;
            SawtoothDetector.Enabled.Value = enabled;
            SilkWasteDetector.enabled.Value = enabled;
            JumpTimingDetector.repress.Value = enabled;
            JumpTimingDetector.sprintjumpRelease.Value = enabled;
        } finally {
            Config.SaveOnConfigSet = saveOnSet;
            if (saveOnSet) Config.Save();
        }
    }
}
