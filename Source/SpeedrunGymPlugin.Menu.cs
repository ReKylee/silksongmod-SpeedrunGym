using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.Menu;
using SpeedrunGym.Source.Moves;
using SpeedrunGym.Source.Speedometer;
using SpeedrunGym.Source.WorldToasts;

namespace SpeedrunGym.Source;

public partial class SpeedrunGymPlugin {
    private void BuildPracticeMenuContent() {
        practiceMenu.BindCoachingToggle(CoachFeedback.Enabled);
        practiceMenu.AddTechniqueCategory("Movement", TechniqueCategory.Movement);
        practiceMenu.AddTechniqueCategory("Combat", TechniqueCategory.Combat);
        practiceMenu.AddTechniqueCategory("Input timing", TechniqueCategory.InputTiming);

        BuildPracticeTab();
        var performance = PerformanceView.Create(
            practiceMenu.AddPerformance("Performance"), practiceMenu.Font, journalArt,
            practiceMenu.RegisterControl, practiceMenu.RefreshNavigation);
        practiceMenu.AttachPerformance(performance);
        practiceMenu.Own(performance);
        practiceMenu.OnOpened(performance.Refresh);

        BuildFeedbackTab();
        BuildShortcutsTab();
    }

    private void BuildPracticeTab() {
        var tab = practiceMenu.AddTab("Practice tools");
        var loadNotice = practiceMenu.AddNotice(tab, "Load a save to use practice tools.");
        var (left, right) = practiceMenu.AddColumns(tab);
        var dummy = practiceMenu.AddGroup(left, "Training dummy", "Place a target beside Hornet.");
        var targets = practiceMenu.CreateActionRow(dummy);
        var spawn = practiceMenu.AddButton(targets, "Spawn dummy", trainingDummy.Spawn, closeOnClick: true);
        var remove = practiceMenu.AddButton(targets, "Remove all", trainingDummy.DespawnAll);
        practiceMenu.AddChoice(dummy, "Contact damage", "Hit effects shows the reaction without losing health.",
            TrainingDummy.ContactDamage,
            ["Off", "Hit effects", "Normal damage"],
            [DummyContactDamage.Off, DummyContactDamage.EffectOnly, DummyContactDamage.Damage]);
        practiceMenu.AddToggle(dummy, "Allow knockback", "", TrainingDummy.TakeKnockback);

        var height = practiceMenu.AddGroup(left, "Jump height", "Compare each jump with a recorded reference.");
        practiceMenu.AddToggle(height, "Show height guide", "Display the height ruler beside Hornet.", JumpHeightGuide.Enabled);
        practiceMenu.AddChoice(height, "Technique", "Each technique keeps its own height reference.",
            JumpHeightGuide.Technique, ["Neutral pogo", "Sprint jump"],
            [JumpHeightTechnique.NeutralPogo, JumpHeightTechnique.SprintJump]);
        practiceMenu.AddButton(height, "Clear height references", JumpHeightGuide.ClearReference);

        var encounter = practiceMenu.AddGroup(right, "Encounters", "Repeat setups with less waiting.");
        practiceMenu.AddChoice(encounter, "Greymoor craw", "Choose when the first craw dives during its flap cycle.",
            ForceCrawPogo.ModeSetting,
            ["Normal", "First flap", "One extra flap", "Two extra flaps"],
            [ForceCrawPogo.Mode.Normal, ForceCrawPogo.Mode.Early, ForceCrawPogo.Mode.Late1, ForceCrawPogo.Mode.Late2]);
        var skip = practiceMenu.AddButton(encounter, "Skip current wait", SkipWait.SkipWaitFeature.RequestSkip, closeOnClick: true);
        practiceMenu.AddToggle(encounter, "Tint unhittable enemies",
            "Mark enemies while they cannot be hit.", UnhittableTint.Enabled);
        var tint = practiceMenu.AddGroup(right, "Enemy tint");
        practiceMenu.AddColor(tint, "Unhittable tint", "", UnhittableTint.TintColor);

        practiceMenu.OnOpened(() => {
            bool loaded = HeroController.UnsafeInstance;
            loadNotice.gameObject.SetActive(!loaded);
            spawn.interactable = remove.interactable = skip.interactable = loaded;
        });
    }

    private void BuildFeedbackTab() {
        var tab = practiceMenu.AddTab("Feedback");
        var (left, right) = practiceMenu.AddColumns(tab);
        var cards = practiceMenu.AddGroup(left, "Result cards");
        practiceMenu.AddChoice(cards, "Position", "Use a glance beside Hornet or a full card in the corner.",
            toastPlacement, ["Top right", "Beside Hornet"], [ToastPlacement.TopRight, ToastPlacement.NearHero]);
        var durationRange = (AcceptableValueRange<float>)toastDuration.Description.AcceptableValues;
        practiceMenu.AddSlider(cards, "Display time", "How long each card stays visible.",
            toastDuration, durationRange.MinValue, durationRange.MaxValue, "s");
        practiceMenu.AddToggle(cards, "Show good attempts", "", CoachFeedback.ShowGood);
        practiceMenu.AddToggle(cards, "Show observed sequences", "Show confirmed sequences without a timing grade.", CoachFeedback.ShowObserved);
        practiceMenu.AddNotice(cards, "Hidden cards still count in Performance.");

        var speed = practiceMenu.AddGroup(right, "Speedometer", "A compact readout of current and top speed.");
        practiceMenu.AddToggle(speed, "Show speedometer", "Record speed while enabled. Top speed stays until reset.", speedometer.Enabled);
        practiceMenu.AddChoice(speed, "Measurement", "Game units per second. Total includes jumps and falls.",
            speedometer.Measurement, ["Horizontal", "Total"], [SpeedMeasurement.Horizontal, SpeedMeasurement.Total]);
        practiceMenu.AddChoice(speed, "Position", "",
            speedometer.Position, ["Bottom right", "Bottom left"], [SpeedometerPosition.BottomRight, SpeedometerPosition.BottomLeft]);
        practiceMenu.AddButton(speed, "Reset top speed", speedometer.ResetTop);

        var timing = practiceMenu.AddGroup(left, "Timing details");
        practiceMenu.AddToggle(timing, "Show milliseconds", "Add timing to corner cards. Full results stay in Performance.", CoachFeedback.ShowTiming);
        practiceMenu.AddToggle(timing, "Show frame counts", "Add rendered frame counts alongside milliseconds.", CoachFeedback.ShowFrames);

        var selection = practiceMenu.AddGroup(right, "All techniques");
        var actions = practiceMenu.CreateActionRow(selection);
        practiceMenu.AddButton(actions, "Enable all", () => SetAllTechniques(true));
        practiceMenu.AddButton(actions, "Disable all", () => SetAllTechniques(false));
    }

    private void BuildShortcutsTab() {
        var tab = practiceMenu.AddTab("Shortcuts");
        var menu = practiceMenu.AddGroup(tab, "Menu");
        practiceMenu.AddShortcut(menu, "Open Speedrun Gym", "F8 by default. You can also open it from pause.", menuShortcut);
        var practice = practiceMenu.AddGroup(tab, "Practice actions", "Unbound shortcuts stay inactive.");
        practiceMenu.AddShortcut(practice, "Spawn training dummy", "Place a target beside Hornet.", trainingDummy.SpawnShortcut);
        practiceMenu.AddShortcut(practice, "Remove training dummies", "Remove every spawned dummy.", trainingDummy.ClearShortcut);
        practiceMenu.AddShortcut(practice, "Skip current wait", "Hold to continue skipping. Press again for a roar.", SkipWait.SkipWaitFeature.Shortcut);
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
