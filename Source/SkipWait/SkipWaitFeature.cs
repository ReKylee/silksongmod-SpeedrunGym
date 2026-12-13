using System;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.WorldToasts;
using UnityEngine;

namespace SpeedrunGym.Source.SkipWait;

/// Entry point of the skip feature, plus the session state that outlives a single request.
internal static class SkipWaitFeature {
    private const float HoldRepeatAfter = 0.1f;

    private static ConfigEntry<KeyboardShortcut> shortcut = null!;
    private static KeyCode mainKey;
    private static KeyCode[] modifierKeys = [];

    internal static SkipRequest? Current { get; private set; }

    // a scene load can't be skipped, but the request goes on once the hero has entered the scene it loaded
    private static SceneLoad? pendingContinuation;

    // a scene from GameManager.LoadScene has no hero entering it; the request goes on once it registers its skippable
    private static LoadContinuation loadContinuation;

    private enum LoadContinuation {
        None,
        // the credits load the completion screen only after the fade of their skip, Cinematic_Stag_travel loads the
        // destination only once it has loaded itself
        NextLoad,
        Registration,
        // EndingSequence.Start begins its cards only after registering
        Update,
    }

    // Time.time of the press; -1 while no hold is tracked
    private static float holdSince = -1f;

    // a roar takes a press of its own, so a hold stops repeating at one
    private static bool holdStoppedAtRoar;

    // the last request's outcome, so a held key only reports to the console when it changes
    private static string? lastOutcome;

    internal static void BindConfig(ConfigFile config) {
        if (shortcut is not null) shortcut.SettingChanged -= OnShortcutChanged;
        shortcut = config.Bind("Practice - Waiting",
            "Skip wait shortcut",
            KeyboardShortcut.Empty,
            "Skip the current cutscene, dialogue or supported wait. Hold to continue skipping; a roar needs a fresh press.");
        shortcut.SettingChanged += OnShortcutChanged;
        CacheShortcut();
    }

    private static void OnShortcutChanged(object sender, EventArgs args) {
        ResetHold();
        CacheShortcut();
    }

    private static void CacheShortcut() {
        mainKey = shortcut.Value.MainKey;
        // KeyboardShortcut.Modifiers creates an iterator. Materialize it only when the binding changes.
        modifierKeys = shortcut.Value.Modifiers.ToArray();
    }

    internal static void Cleanup() {
        if (shortcut is not null) shortcut.SettingChanged -= OnShortcutChanged;
        Current = null;
        CancelContinuation();
        mainKey = KeyCode.None;
        modifierKeys = [];
        RoutineTracker.Clear();
        try {
            EventDelivery.ResumeOwnedRoutine();
        } finally {
            RequestPatches.Cleanup();
        }
    }

    internal static void CancelContinuation() {
        pendingContinuation = null;
        loadContinuation = LoadContinuation.None;
        ResetHold();
    }

    private static void ResetHold() {
        holdSince = -1f;
        holdStoppedAtRoar = false;
        lastOutcome = null;
    }

    internal static void Update() {
        if (IsShortcut(requireNewPress: true)) RequestSkip();
        UpdateHold();
        ContinueAfterSkippableRegistered();
    }

    internal static void RequestSkip() {
        SkipLog log = new();
        log.Line($"Skip requested (frame {Time.frameCount})");
        if (Current != null) {
            log.Line("Still skipping");
            return;
        }
        holdSince = Time.time;
        Report(RunSkip(log));
    }

    private static void UpdateHold() {
        if (holdSince < 0f) return;

        if (!IsShortcut(requireNewPress: false)) {
            ResetHold();
            return;
        }
        if (!holdStoppedAtRoar && Time.time - holdSince >= HoldRepeatAfter) Report(RunSkip());
    }

    /// unlike KeyboardShortcut.IsDown/IsPressed, other held keys don't block it, e.g. moving while skipping
    private static bool IsShortcut(bool requireNewPress) {
        if (mainKey == KeyCode.None) return false;
        var input = UnityInput.Current;
        if (!(requireNewPress ? input.GetKeyDown(mainKey) : input.GetKey(mainKey))) return false;
        foreach (var modifier in modifierKeys) {
            if (!input.GetKey(modifier)) return false;
        }
        return true;
    }

    private static void Report(string outcome) {
        if (outcome == lastOutcome) return;
        lastOutcome = outcome;
        if (DebugModInterop.Installed) DebugModInterop.LogConsole(outcome);
        WorldToastManager.ShowCoach("skip-wait", "Skip wait", CoachVerdict.Observed,
            outcome == "Nothing to skip" ? "There is no active wait to skip." : "Skipped the current wait.");
    }

    internal static string RunSkip(SkipLog? log = null) {
        log ??= new SkipLog();
        SkipRequest request = new(log);
        try {
            RequestPatches.Ensure();
            Current = request;
            string outcome = request.Run();
            if (request.StoppedAtRoar) holdStoppedAtRoar = true;
            return outcome;
        } catch {
            CancelContinuation();
            throw;
        } finally {
            Current = null;
        }
    }

    internal static void ContinueAfterSceneLoad(SceneLoad load) {
        Log($"waiting for the load of {load.TargetSceneName} to continue");
        pendingContinuation = load;
    }

    internal static void ContinueWithNextLoad() => loadContinuation = LoadContinuation.NextLoad;

    internal static void SceneTransitionBegun(SceneLoad load) {
        if (loadContinuation != LoadContinuation.NextLoad) return;
        loadContinuation = LoadContinuation.None;
        ContinueAfterSceneLoad(load);
    }

    internal static void LoadingFastTravelCutscene(string scene) {
        if (Current == null || !SkipRules.IsFastTravelCutscene(scene)) return;
        Log($"{scene} skips its video");
        StaticVariableList.SetValue("SkipCutscene", true);
        ContinueWithNextLoad();
    }

    internal static void LoadedWithoutEntry(SceneLoad load) {
        if (Current == null && loadContinuation != LoadContinuation.NextLoad) return;
        Log($"waiting for {load.TargetSceneName} to register its skippable to continue");
        loadContinuation = LoadContinuation.Registration;
    }

    internal static void SkippableRegistered() {
        if (loadContinuation == LoadContinuation.Registration) loadContinuation = LoadContinuation.Update;
    }

    private static void ContinueAfterSkippableRegistered() {
        if (loadContinuation != LoadContinuation.Update) return;
        loadContinuation = LoadContinuation.None;
        Log("continuing after the scene registered its skippable");
        Report(RunSkip());
    }

    /// after the entry gate's AfterEntry, which sends FINISH ENTRY to custom entry fsms like waking up on the ground
    internal static void ContinueOnceEntered() {
        if (pendingContinuation is not { } load) return;
        pendingContinuation = null;
        if (GameManager.instance.LastSceneLoad != load) {
            Log($"not continuing, another scene load replaced the one of {load.TargetSceneName}");
            return;
        }
        Log($"continuing after entering {load.TargetSceneName}");
        if (Current == null) Report(RunSkip());
    }

    private static void Log(string message) => (Current?.Log ?? new SkipLog()).Line(message);
}
