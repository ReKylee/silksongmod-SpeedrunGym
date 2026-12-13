using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using DebugMod.SaveStates;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.Moves;
using SpeedrunGym.Source.WorldToasts;
using CommandPaletteItem = DebugMod.UI.CommandPalette.CommandPaletteItem;

namespace SpeedrunGym.Source;

public partial class SpeedrunGymPlugin {
    // Resolve optional method bodies only after DebugMod is present.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void RegisterInDebugMod() => debugModMenu = new DebugModMenu(this);

    private sealed class DebugModMenu : IDisposable {
        // Unity scans every loaded type, including nested types. Keep field layouts independent
        // of DebugMod while retaining the cached items its palette history identifies by reference.
        private IList? gymMenuItems;
        private IList? coachingMenuItems;
        private IList? movementMenuItems;
        private IList? combatMenuItems;
        private IList? inputMenuItems;
        private IList? practiceMenuItems;
        private IList? dummyMenuItems;
        private IList? crawMenuItems;
        private IList? feedbackMenuItems;
        private IList? placementMenuItems;
        private IList? durationMenuItems;
        private IList? toleranceMenuItems;

        private readonly SpeedrunGymPlugin plugin;
        private readonly IList unavailableItems;
        private bool disposed;
        private bool IsLive => !disposed && plugin;
        private readonly Delegate saveStateChanged;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal DebugModMenu(SpeedrunGymPlugin plugin) {
            this.plugin = plugin;
            unavailableItems = new List<CommandPaletteItem>();
            Action<SaveState> handler = OnSaveStateChanged;
            saveStateChanged = handler;
            DebugModInterop.RegisterSubmenu(() => "Speedrun Gym", GetGymMenu);
            SaveState.BeforeLoad += handler;
            SaveState.AfterLoad += handler;
        }

        private void OnSaveStateChanged(SaveState _) {
            if (!IsLive) return;
            try {
                plugin.OnSaveStateChanged();
            } catch (Exception e) {
                Log.Error("Could not reset practice state for the savestate", e);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Dispose() {
            disposed = true;
            var handler = (Action<SaveState>)saveStateChanged;
            SaveState.BeforeLoad -= handler;
            SaveState.AfterLoad -= handler;
            GC.SuppressFinalize(this);
        }

        private List<CommandPaletteItem> GetGymMenu() => !IsLive
            ? (List<CommandPaletteItem>)unavailableItems
            : (List<CommandPaletteItem>)(gymMenuItems ??= new List<CommandPaletteItem> {
                DebugModInterop.CreateSubmenu("Coaching", GetCoachingMenu),
                DebugModInterop.CreateSubmenu("Practice", GetPracticeMenu),
                DebugModInterop.CreateSubmenu("Feedback", GetFeedbackMenu),
            });

        private List<CommandPaletteItem> GetCoachingMenu() =>
            (List<CommandPaletteItem>)(coachingMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigToggle("Enable coaching", CoachFeedback.Enabled),
                DebugModInterop.CreateSubmenu("Movement", GetMovementMenu),
                DebugModInterop.CreateSubmenu("Combat", GetCombatMenu),
                DebugModInterop.CreateSubmenu("Input timing", GetInputMenu),
                CreateAction("Enable all techniques", () => SetAllTechniques(true)),
                CreateAction("Disable all techniques", () => SetAllTechniques(false)),
                CreateAction("Reset current attempt", ResetCoaching),
            });

        private List<CommandPaletteItem> GetMovementMenu() =>
            (List<CommandPaletteItem>)(movementMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigToggle("Pogo dashes", TechniqueCoach.PogoDashes),
                CreateConfigToggle("Jump dashes", TechniqueCoach.JumpDashes),
                CreateConfigToggle("Stepjumps and lazyman jumps", TechniqueCoach.StepJumps),
                CreateConfigToggle("Coyote jumps", TechniqueCoach.CoyoteJumps),
                CreateConfigToggle("Neutral pogo landings", PogoEndlagDetector.enabled),
                CreateConfigToggle("Queued walljumps", WallJumpDetector.enabled),
                CreateConfigToggle("Dash vaults", VaultDetector.enabled),
                CreateConfigToggle("Dash-bind stalls", AdvancedTechniqueDetector.DashBinds),
                CreateConfigToggle("Down-dash glides", AdvancedTechniqueDetector.DownDashGlides),
                CreateConfigToggle("Clawline chains", AdvancedTechniqueDetector.ClawlineChains),
                CreateConfigToggle("Brew movement", AdvancedTechniqueDetector.ToolTransitions),
            });

        private List<CommandPaletteItem> GetCombatMenu() =>
            (List<CommandPaletteItem>)(combatMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigToggle("Needle dash resets", TechniqueCoach.NeedleDashResets),
                CreateConfigToggle("Spear cancels", AdvancedTechniqueDetector.SpearCancels),
                CreateConfigToggle("Pogo dash follow-ups", AdvancedTechniqueDetector.PogoDashSlashes),
                CreateConfigToggle("Dash attack dashing", AdvancedTechniqueDetector.DashAttackChains),
                CreateConfigToggle("Sawtooth Circlet", SawtoothDetector.Enabled),
                CreateConfigToggle("Silk capacity", SilkWasteDetector.enabled),
            });

        private List<CommandPaletteItem> GetInputMenu() =>
            (List<CommandPaletteItem>)(inputMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigToggle("Air jump repress", JumpTimingDetector.repress),
                CreateConfigToggle("Sprint jump height", JumpTimingDetector.sprintjumpRelease),
            });

        private List<CommandPaletteItem> GetPracticeMenu() =>
            (List<CommandPaletteItem>)(practiceMenuItems ??= new List<CommandPaletteItem> {
                DebugModInterop.CreateSubmenu("Training dummy", GetDummyMenu),
                DebugModInterop.CreateSubmenu("Craw timing", GetCrawMenu),
                CreateAction("Skip current wait", SkipWait.SkipWaitFeature.RequestSkip),
                CreateConfigToggle("Tint unhittable enemies", UnhittableTint.Enabled),
            });

        private List<CommandPaletteItem> GetDummyMenu() =>
            (List<CommandPaletteItem>)(dummyMenuItems ??= new List<CommandPaletteItem> {
                CreateAction("Spawn training dummy", plugin.trainingDummy.Spawn),
                CreateAction("Remove training dummies", plugin.trainingDummy.DespawnAll),
                CreateConfigToggle("Take knockback", TrainingDummy.TakeKnockback),
                CreateConfigChoice("No contact damage", TrainingDummy.ContactDamage, DummyContactDamage.Off),
                CreateConfigChoice("Contact effects without health loss", TrainingDummy.ContactDamage, DummyContactDamage.EffectOnly),
                CreateConfigChoice("Normal contact damage", TrainingDummy.ContactDamage, DummyContactDamage.Damage),
            });

        private List<CommandPaletteItem> GetCrawMenu() =>
            (List<CommandPaletteItem>)(crawMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigChoice("Normal timing", ForceCrawPogo.ModeSetting, ForceCrawPogo.Mode.Normal),
                CreateConfigChoice("Dive on the first flap", ForceCrawPogo.ModeSetting, ForceCrawPogo.Mode.Early),
                CreateConfigChoice("Dive after one extra flap", ForceCrawPogo.ModeSetting, ForceCrawPogo.Mode.Late1),
                CreateConfigChoice("Dive after two extra flaps", ForceCrawPogo.ModeSetting, ForceCrawPogo.Mode.Late2),
            });

        private List<CommandPaletteItem> GetFeedbackMenu() =>
            (List<CommandPaletteItem>)(feedbackMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigToggle("Show good attempts", CoachFeedback.ShowGood),
                CreateConfigToggle("Show observed sequences", CoachFeedback.ShowObserved),
                CreateConfigToggle("Show timing details", CoachFeedback.ShowTiming),
                CreateConfigToggle("Show frame counts", CoachFeedback.ShowFrames),
                DebugModInterop.CreateSubmenu("Position", GetPlacementMenu),
                DebugModInterop.CreateSubmenu("Display time", GetDurationMenu),
                DebugModInterop.CreateSubmenu("Timing tolerance", GetToleranceMenu),
                CreateAction("Clear feedback", WorldToastManager.ClearAll),
            });

        private List<CommandPaletteItem> GetPlacementMenu() =>
            (List<CommandPaletteItem>)(placementMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigChoice("Top right", plugin.toastPlacement, ToastPlacement.TopRight),
                CreateConfigChoice("Beside Hornet", plugin.toastPlacement, ToastPlacement.NearHero),
            });

        private List<CommandPaletteItem> GetDurationMenu() =>
            (List<CommandPaletteItem>)(durationMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigChoice("2 seconds", plugin.toastDuration, 2f),
                CreateConfigChoice("3 seconds", plugin.toastDuration, 3f),
                CreateConfigChoice("5 seconds", plugin.toastDuration, 5f),
                CreateConfigChoice("8 seconds", plugin.toastDuration, 8f),
            });

        private List<CommandPaletteItem> GetToleranceMenu() =>
            (List<CommandPaletteItem>)(toleranceMenuItems ??= new List<CommandPaletteItem> {
                CreateConfigChoice("0 ms after the first observed opportunity", CoachFeedback.GoodWindowMs, 0f),
                CreateConfigChoice("35 ms after the first observed opportunity", CoachFeedback.GoodWindowMs, 35f),
                CreateConfigChoice("70 ms after the first observed opportunity", CoachFeedback.GoodWindowMs, 70f),
            });

        private CommandPaletteItem CreateAction(string title, Action action) =>
            DebugModInterop.CreateAction(title, () => {
                if (IsLive) action();
            });

        private CommandPaletteItem CreateConfigToggle(string title, ConfigEntry<bool> entry) =>
            DebugModInterop.CreateToggle(title, () => IsLive && entry.Value, () => {
                if (IsLive) entry.Value = !entry.Value;
            });

        private CommandPaletteItem CreateConfigChoice<T>(string title, ConfigEntry<T> entry, T value) =>
            DebugModInterop.CreateToggle(title, () => IsLive && EqualityComparer<T>.Default.Equals(entry.Value, value), () => {
                if (IsLive) entry.Value = value;
            });

        private void SetAllTechniques(bool enabled) {
            bool saveOnSet = plugin.Config.SaveOnConfigSet;
            plugin.Config.SaveOnConfigSet = false;
            try {
                if (enabled) CoachFeedback.Enabled.Value = enabled;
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
                plugin.Config.SaveOnConfigSet = saveOnSet;
                if (saveOnSet) plugin.Config.Save();
            }
        }
    }
}
