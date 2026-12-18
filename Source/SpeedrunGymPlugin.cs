using System;
using System.Collections;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using HutongGames.PlayMaker;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.Menu;
using SpeedrunGym.Source.Moves;
using SpeedrunGym.Source.Speedometer;
using SpeedrunGym.Source.WorldToasts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedrunGym.Source;

[BepInAutoPlugin("io.github.jakobhellermann.speedrungym")]
[BepInDependency("org.silksong-modding.assethelper")]
public partial class SpeedrunGymPlugin : BaseUnityPlugin {
    internal static SpeedrunGymPlugin Instance = null!;

    private readonly TrainingDummy trainingDummy = new();
    private Harmony? harmony;
    private readonly MenuSession menuSession = new();
    private JournalArt journalArt = null!;
    private PracticeMenu practiceMenu = null!;
    private ConfigEntry<KeyboardShortcut> menuShortcut = null!;
    private PreHeroUpdate preHeroUpdate = null!;
    private WorldToastManager worldToasts = null!;
    private SpeedometerOverlay speedometer = null!;
    private ConfigEntry<float> toastDuration = null!;
    private ConfigEntry<ToastPlacement> toastPlacement = null!;
    private HeroController? observedHero;
    private bool initialized;
    private bool restoreAutomaticSave;
    private bool pendingConfigSave;
    private int lastMenuUpdateFrame = -1;

    internal bool MenuCapturesInput => menuSession.BlocksGameInput;
    internal bool MenuCapturesShortcut => practiceMenu is not null
        && (practiceMenu.IsCapturingShortcut || practiceMenu.LastCapturedFrame == Time.frameCount);

    private void Awake() {
        Instance = this;
        Log.Init(Logger);

        TechniqueCatalog.BindConfig(Config);
        CoachFeedback.BindConfig(Config);
        JumpHeightGuide.BindConfig(Config);
        TechniqueCoach.BindConfig(Config);
        ForceCrawPogo.BindConfig(Config);
        PogoEndlagDetector.BindConfig(Config);
        JumpTimingDetector.BindConfig(Config);
        WallJumpDetector.BindConfig(Config);
        VaultDetector.BindConfig(Config);
        SilkWasteDetector.BindConfig(Config);
        UnhittableTint.BindConfig(Config);
        trainingDummy.BindConfig(Config);
        SkipWait.SkipWaitFeature.BindConfig(Config);
        journalArt = new JournalArt();
        speedometer = new SpeedometerOverlay(Config, journalArt.Readout);

        menuShortcut = Config.Bind("Menu", "Open menu shortcut",
            new KeyboardShortcut(KeyCode.F8),
            "Open or close the Speedrun Gym menu. Escape closes the menu or cancels shortcut recording.");

        if (menuShortcut.Value.Equals(new KeyboardShortcut(KeyCode.G, KeyCode.LeftControl)))
            menuShortcut.Value = new KeyboardShortcut(KeyCode.F8);

        toastDuration = Config.Bind("Feedback", "Display time in seconds", 3f,
            new ConfigDescription("How long each feedback card remains visible, including its fade.",
                new AcceptableValueRange<float>(1f, 10f)));
        toastPlacement = Config.Bind("Feedback", "Position", ToastPlacement.TopRight,
            "TopRight keeps feedback in a fixed corner. NearHero places it beside Hornet.");
        ApplyToastSettings();
        Config.SettingChanged += OnSettingChanged;

        worldToasts = WorldToastManager.Create(journalArt.Readout);
        preHeroUpdate = gameObject.AddComponent<PreHeroUpdate>();
        SceneManager.sceneLoaded += OnSceneLoaded;

        // Keep the Harmony instance even if a patch fails, so partial installation can be undone.
        harmony = new Harmony(Id);
        try {
            harmony.PatchAll(GetType().Assembly);
            initialized = true;
            Log.Info($"Plugin {Name} ({Id}) loaded");
        } catch (Exception e) {
            harmony.UnpatchSelf();
            Log.Error("Could not install Speedrun Gym patches", e);
        }
    }

    private void Start() {
        if (!initialized) return;
        try {
            practiceMenu = PracticeMenu.Create(menuShortcut, OnMenuVisibilityChanged, journalArt);
            BuildPracticeMenuContent();
        } catch (Exception e) {
            DisablePracticeMenu(e);
        }
    }

    internal void UpdatePracticeMenuOnce() {
        if (!initialized || lastMenuUpdateFrame == Time.frameCount) return;
        lastMenuUpdateFrame = Time.frameCount;
        try {
            menuSession.AdvanceFrame();
            practiceMenu?.Update();
        } catch (Exception e) {
            DisablePracticeMenu(e);
        }
    }

    private void DisablePracticeMenu(Exception exception) {
        Cleanup(() => practiceMenu?.Dispose());
        Cleanup(menuSession.Close);
        practiceMenu = null!;
        Log.Error("Could not use the Speedrun Gym menu", exception);
    }

    private void OnMenuVisibilityChanged(bool open) {
        ResetCoaching();
        if (open) {
            speedometer.Suspend();
            menuSession.Open();
            restoreAutomaticSave = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            return;
        }

        menuSession.Close();
        Config.SaveOnConfigSet = restoreAutomaticSave;
        if (!pendingConfigSave) return;
        pendingConfigSave = false;
        Config.Save();
    }

    private void OnSettingChanged(object sender, SettingChangedEventArgs args) {
        pendingConfigSave |= menuSession.IsOpen;
        var entry = args.ChangedSetting;
        if (ReferenceEquals(entry, toastDuration)) ApplyToastSettings();
        else if (ReferenceEquals(entry, toastPlacement)) {
            WorldToastManager.ClearAll();
            ApplyToastSettings();
        }

        if (entry.Definition.Section.StartsWith("Coaching - ", StringComparison.Ordinal)
            || ReferenceEquals(entry, CoachFeedback.Enabled)
            || entry.Definition.Section.StartsWith("Technique - ", StringComparison.Ordinal)) ResetCoaching();
    }

    private void ApplyToastSettings() {
        WorldToastManager.MaxAge = toastDuration.Value;
        WorldToastManager.Placement = toastPlacement.Value;
    }

    internal bool PrepareCoaching(HeroController? hero) {
        if (!initialized || MenuCapturesInput || hero is null || !hero || !TechniqueCoach.HasPlayableHero(hero)) {
            if (!ReferenceEquals(observedHero, null)) ResetCoaching();
            return false;
        }

        // Hit stop freezes game time between swings. Only a real interruption cancels the attempt.
        if (Time.timeScale <= 0f) return false;
        if (!ReferenceEquals(observedHero, hero)) {
            ResetCoaching();
            observedHero = hero;
        }
        return true;
    }

    internal static void ResetCoaching() {
        TechniqueCoach.Reset();
        PogoEndlagDetector.Reset();
        JumpTimingDetector.Reset();
        WallJumpDetector.Reset();
        VaultDetector.Reset();
        JumpHeightGuide.Reset();
        WorldToastManager.ClearAll();
        if (Instance) Instance.observedHero = null;
    }

    private void Update() {
        if (!initialized) return;
        try {
            bool wasCapturingInput = MenuCapturesInput;
            UpdatePracticeMenuOnce();
            if (wasCapturingInput || MenuCapturesInput) return;
            SkipWait.SkipWaitFeature.Update();
        } catch (Exception e) {
            Log.Error("Error while updating practice shortcuts", e);
        }
    }

    private void LateUpdate() {
        if (!initialized) return;
        var hero = HeroController.UnsafeInstance;
        try {
            if (PrepareCoaching(hero)) {
                TechniqueCoach.LateUpdate();
                JumpHeightGuide.LateUpdate();
                PogoEndlagDetector.LateUpdate();
                WallJumpDetector.LateUpdate();
                // Walljump feedback claims its jump input before the general repress detector.
                JumpTimingDetector.LateUpdate();
                VaultDetector.LateUpdate();
            }
            if (!MenuCapturesInput) trainingDummy.LateUpdate();
            UnhittableTint.LateUpdate();
        } catch (Exception e) {
            ResetCoaching();
            Log.Error("Error while updating practice feedback", e);
        }

        // Feedback must still expire if a detector fails.
        worldToasts.Update();
        speedometer.LateUpdate(hero, MenuCapturesInput);
    }

    private void FixedUpdate() {
        if (initialized) speedometer.Sample(HeroController.UnsafeInstance, MenuCapturesInput);
    }

    private void OnDestroy() {
        initialized = false;
        Config.SettingChanged -= OnSettingChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Destroy(preHeroUpdate);
        Cleanup(() => practiceMenu?.Dispose());
        Cleanup(menuSession.Dispose);
        Cleanup(() => harmony?.UnpatchSelf());
        Cleanup(ResetCoaching);
        Cleanup(ForceCrawPogo.Cleanup);
        Cleanup(SkipWait.SkipWaitFeature.Cleanup);
        Cleanup(trainingDummy.Dispose);
        Cleanup(UnhittableTint.Dispose);
        Cleanup(JumpHeightGuide.Dispose);
        Cleanup(() => speedometer?.Dispose());
        Cleanup(() => worldToasts?.Destroy());
        Cleanup(() => journalArt?.Dispose());
        if (ReferenceEquals(Instance, this)) Instance = null!;
        Log.Info($"Plugin {Name} ({Id}) unloaded");
    }

    private static void Cleanup(Action action) {
        try {
            action();
        } catch (Exception e) {
            Log.Error("Error while cleaning up Speedrun Gym", e);
        }
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode loadMode) {
        try {
            if (Instance) Instance.speedometer?.Suspend();
            if (Instance) Instance.practiceMenu?.Close();
            ResetCoaching();
            JumpHeightGuide.OnSceneLoaded();
            ForceCrawPogo.OnSceneLoaded();
            if (Instance) Instance.trainingDummy.OnSceneLoaded();
            UnhittableTint.OnSceneLoaded();
        } catch (Exception e) {
            Log.Error("Error while resetting practice state", e);
        }
    }

    internal void PrepareSceneTransition() {
        Cleanup(() => speedometer?.Suspend());
        Cleanup(() => practiceMenu?.Close());
        Cleanup(ResetCoaching);
        Cleanup(trainingDummy.CancelPendingSpawns);
    }

    internal static new void StartCoroutine(IEnumerator coroutine) {
        if (Instance) ((MonoBehaviour)Instance).StartCoroutine(coroutine);
    }
}

[HarmonyPatch]
internal static class FsmStatePatches {
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Fsm), nameof(Fsm.EnterState), typeof(FsmState))]
    private static void EnterState(Fsm __instance, FsmState state) {
        try {
            ForceCrawPogo.OnEnterState(__instance, state);
            VaultDetector.OnEnterState(__instance, state);
            JumpHeightGuide.OnEnterState(__instance, state);
            TechniqueCoach.OnEnterState(__instance, state);
        } catch (Exception e) {
            Log.Error(e);
        }
    }
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.BeginSceneTransition))]
internal static class PracticeScenePatches {
    [HarmonyPrefix]
    private static void BeforeTransition() {
        if (SpeedrunGymPlugin.Instance) SpeedrunGymPlugin.Instance.PrepareSceneTransition();
    }
}
