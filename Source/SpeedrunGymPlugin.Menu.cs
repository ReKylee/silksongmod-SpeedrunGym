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
        practiceMenu.AddNavigationGroup("Techniques");
        practiceMenu.AddTechniqueCategory("Movement", "Choose a drill, read its inputs, then start practice.",
            TechniqueCategory.Movement);
        practiceMenu.AddTechniqueCategory("Combat", "Needle, Silkspear, Clawline and Sawtooth Circlet drills.",
            TechniqueCategory.Combat);
        practiceMenu.AddTechniqueCategory("Input timing", "Jump releases, height and skill inputs.",
            TechniqueCategory.InputTiming);

        practiceMenu.AddNavigationGroup("Session");
        BuildPracticeTab();
        var performance = PerformanceView.Create(
            practiceMenu.AddPerformance("Performance", "Review results and choose what to adjust next."), practiceMenu.Font,
            practiceMenu.RegisterControl, practiceMenu.RefreshNavigation);
        practiceMenu.AttachPerformance(performance);
        practiceMenu.Own(performance);
        practiceMenu.OnOpened(performance.Refresh);

        practiceMenu.AddNavigationGroup("Preferences");
        BuildFeedbackTab();
        BuildShortcutsTab();
    }

    private void BuildPracticeTab() {
        var tab = practiceMenu.AddTab("Practice tools", "Set up a target, height guide or repeatable encounter.");
        var loadNotice = practiceMenu.AddNotice(tab, "Load a save to use practice tools.");
        var dummy = practiceMenu.AddGroup(tab, "Training dummy", "Place a target beside Hornet.");
        var spawn = practiceMenu.AddButton(dummy, "Spawn training dummy", trainingDummy.Spawn, closeOnClick: true);
        var remove = practiceMenu.AddButton(dummy, "Remove training dummies", trainingDummy.DespawnAll);
        practiceMenu.AddChoice(dummy, "Contact damage", "Hit effects shows the reaction without losing health.",
            TrainingDummy.ContactDamage,
            ["Off", "Hit effects", "Normal damage"],
            [DummyContactDamage.Off, DummyContactDamage.EffectOnly, DummyContactDamage.Damage]);
        practiceMenu.AddToggle(dummy, "Allow knockback", "Let attacks push the dummy.", TrainingDummy.TakeKnockback);

        var height = practiceMenu.AddGroup(tab, "Jump height", "Compare each jump with a recorded reference.");
        practiceMenu.AddToggle(height, "Show height guide", "Display the height ruler beside Hornet.", JumpHeightGuide.Enabled);
        practiceMenu.AddChoice(height, "Technique", "Each technique keeps its own height reference.",
            JumpHeightGuide.Technique, ["Neutral pogo", "Sprint jump"],
            [JumpHeightTechnique.NeutralPogo, JumpHeightTechnique.SprintJump]);
        practiceMenu.AddButton(height, "Clear height references", JumpHeightGuide.ClearReference);

        var encounter = practiceMenu.AddGroup(tab, "Encounters", "Repeat setups with less waiting.");
        practiceMenu.AddChoice(encounter, "Greymoor craw", "Choose when the first craw dives during its flap cycle.",
            ForceCrawPogo.ModeSetting,
            ["Normal", "First flap", "One extra flap", "Two extra flaps"],
            [ForceCrawPogo.Mode.Normal, ForceCrawPogo.Mode.Early, ForceCrawPogo.Mode.Late1, ForceCrawPogo.Mode.Late2]);
        var skip = practiceMenu.AddButton(encounter, "Skip current wait", SkipWait.SkipWaitFeature.RequestSkip, closeOnClick: true);
        practiceMenu.AddToggle(encounter, "Tint unhittable enemies",
            "Mark enemies while they cannot be hit.", UnhittableTint.Enabled);
        var tint = practiceMenu.AddDisclosure(encounter, "Tint colors");
        practiceMenu.AddColor(tint, "Unhittable tint", "", UnhittableTint.TintColor);
        practiceMenu.AddButton(tab, "Reset current attempt", ResetCoaching);
        practiceMenu.OnOpened(() => {
            bool loaded = HeroController.UnsafeInstance;
            loadNotice.gameObject.SetActive(!loaded);
            spawn.interactable = remove.interactable = skip.interactable = loaded;
        });
    }

    private void BuildFeedbackTab() {
        var tab = practiceMenu.AddTab("Feedback", "Choose which results appear while you play.");
        var cards = practiceMenu.AddGroup(tab, "Result cards");
        practiceMenu.AddChoice(cards, "Position", "Use a glance beside Hornet or a full card in the corner.",
            toastPlacement, ["Top right", "Beside Hornet"], [ToastPlacement.TopRight, ToastPlacement.NearHero]);
        var durationRange = (AcceptableValueRange<float>)toastDuration.Description.AcceptableValues;
        practiceMenu.AddSlider(cards, "Display time", "How long each card stays visible.",
            toastDuration, durationRange.MinValue, durationRange.MaxValue, "s");
        practiceMenu.AddToggle(cards, "Show good attempts", "Show a card when the target is met.", CoachFeedback.ShowGood);
        practiceMenu.AddToggle(cards, "Show observed sequences", "Show confirmed sequences without a timing grade.", CoachFeedback.ShowObserved);
        practiceMenu.AddNotice(cards, "Hidden cards still count in Performance.");
        practiceMenu.AddButton(cards, "Clear visible cards", WorldToastManager.ClearAll);

        var speed = practiceMenu.AddGroup(tab, "Speedometer", "A compact readout of current and top speed.");
        practiceMenu.AddToggle(speed, "Show speedometer", "Record speed while enabled. Top speed stays until reset.", speedometer.Enabled);
        practiceMenu.AddChoice(speed, "Measurement", "Game units per second. Total includes jumps and falls.",
            speedometer.Measurement, ["Horizontal", "Total"], [SpeedMeasurement.Horizontal, SpeedMeasurement.Total]);
        practiceMenu.AddChoice(speed, "Position", "Keep the readout in a bottom corner.",
            speedometer.Position, ["Bottom right", "Bottom left"], [SpeedometerPosition.BottomRight, SpeedometerPosition.BottomLeft]);
        practiceMenu.AddButton(speed, "Reset top speed", speedometer.ResetTop);

        var timing = practiceMenu.AddGroup(tab, "Timing details", "Per-technique margins are in each drill's Timing settings.");
        practiceMenu.AddToggle(timing, "Show milliseconds", "Add timing to corner cards. Full results stay in Performance.", CoachFeedback.ShowTiming);
        practiceMenu.AddToggle(timing, "Show frame counts", "Add rendered frame counts alongside milliseconds.", CoachFeedback.ShowFrames);

        var verdicts = practiceMenu.AddGroup(tab, "Reading a result");
        practiceMenu.AddNotice(verdicts, "Good: the target was met.\nAlmost: the sequence worked; adjust the highlighted step.\nMissed: a required step or outcome was missing.\nObserved: the sequence was confirmed without a timing grade.");
        var selection = practiceMenu.AddDisclosure(tab, "Change all technique selections");
        practiceMenu.AddButton(selection, "Enable all techniques", () => SetAllTechniques(true));
        practiceMenu.AddButton(selection, "Disable all techniques", () => SetAllTechniques(false));
    }

    private void BuildShortcutsTab() {
        var tab = practiceMenu.AddTab("Shortcuts", "Select a binding, then press the keys you want to use.");
        var menu = practiceMenu.AddGroup(tab, "Menu");
        practiceMenu.AddShortcut(menu, "Open Speedrun Gym", "Default: Left Ctrl + G.", menuShortcut, allowClear: false);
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
