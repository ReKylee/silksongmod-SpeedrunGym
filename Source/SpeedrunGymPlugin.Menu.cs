using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.Menu;
using SpeedrunGym.Source.Moves;
using SpeedrunGym.Source.WorldToasts;

namespace SpeedrunGym.Source;

public partial class SpeedrunGymPlugin {
    private void BuildPracticeMenuContent() {
        practiceMenu.AddTechniqueCategory("Movement", "Choose a technique to see its inputs and coaching target.",
            TechniqueCategory.Movement);
        practiceMenu.AddTechniqueCategory("Combat", "Practice attack sequences and confirmed hit outcomes.",
            TechniqueCategory.Combat);
        practiceMenu.AddTechniqueCategory("Input timing", "Practice releases, represses and jump-height control.",
            TechniqueCategory.InputTiming);
        BuildPracticeTab();

        var performance = PerformanceView.Create(
            practiceMenu.AddPerformance("Performance", "Review recent attempts and timing."), practiceMenu.Font,
            practiceMenu.RegisterControl, practiceMenu.RefreshNavigation);
        practiceMenu.Own(performance);
        practiceMenu.OnOpened(performance.Refresh);

        BuildSettingsTab();
        BuildControlsTab();
    }

    private void BuildPracticeTab() {
        var tab = practiceMenu.AddTab("Practice", "Set up repeatable attempts in a loaded save.");
        practiceMenu.AddSection(tab, "Jump height", "Compare attempts with an observed height reference.");
        practiceMenu.AddToggle(tab, "Show height guide", "Show the current jump and the saved reference.", JumpHeightGuide.Enabled);
        practiceMenu.AddChoice(tab, "Height technique", "Keep separate references for neutral pogos and sprint jumps.",
            JumpHeightGuide.Technique, ["Neutral pogo", "Sprint jump"],
            [JumpHeightTechnique.NeutralPogo, JumpHeightTechnique.SprintJump]);
        practiceMenu.AddButton(tab, "Clear height references", JumpHeightGuide.ClearReference);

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

    private void BuildSettingsTab() {
        var tab = practiceMenu.AddTab("Settings", "Choose when coaching appears and where to read it.");
        practiceMenu.AddSection(tab, "Coaching");
        practiceMenu.AddToggle(tab, "Enable coaching",
            "Pause feedback and height guidance without changing your selected drills.", CoachFeedback.Enabled);
        practiceMenu.AddButton(tab, "Enable all techniques", () => SetAllTechniques(true));
        practiceMenu.AddButton(tab, "Disable all techniques", () => SetAllTechniques(false));
        practiceMenu.AddButton(tab, "Reset current attempt", ResetCoaching);
        practiceMenu.AddSection(tab, "Verdicts");
        practiceMenu.AddToggle(tab, "Show good attempts",
            "Show feedback when the measured target is met.", CoachFeedback.ShowGood);
        practiceMenu.AddToggle(tab, "Show observed sequences",
            "Show useful observations that have no timing grade.", CoachFeedback.ShowObserved);

        practiceMenu.AddSection(tab, "Timing details");
        practiceMenu.AddToggle(tab, "Show timing details",
            "Include timing in corner feedback. Full results remain in Performance.", CoachFeedback.ShowTiming);
        practiceMenu.AddToggle(tab, "Show frame counts",
            "Include observed rendered frames alongside milliseconds.", CoachFeedback.ShowFrames);

        practiceMenu.AddSection(tab, "Feedback cards");
        practiceMenu.AddChoice(tab, "Position", "Use one compact card beside Hornet or detailed cards in the corner.",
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
            TechniqueCatalog.SetAllEnabled(enabled);
        } finally {
            Config.SaveOnConfigSet = saveOnSet;
            if (saveOnSet) Config.Save();
        }
    }
}
