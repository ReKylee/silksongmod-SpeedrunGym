using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using SpeedrunGym.Configuration;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Game.Hooks;
using SpeedrunGym.Journal;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Sequences;
using SpeedrunGym.Tools;
using UnityEngine;
using UnityEngine.SceneManagement;
using static SpeedrunGym.Journal.ShortcutEditor;

namespace SpeedrunGym;

/// <summary>
/// Connects the game's callbacks to practice and the journal. The plugin owns the
/// subscriptions and Harmony patches for its lifetime, across room changes.
/// </summary>
[BepInAutoPlugin("io.github.rekylee.speedrungymplus")]
[BepInDependency("org.silksong-modding.assethelper")]
public partial class SpeedrunGymPlusPlugin : BaseUnityPlugin {
    private readonly Harmony hooks = new(Id);
    private Settings settings = null!;
    private PracticeTools tools = null!;
    private Training training = null!;
    private HeightGuide height = null!;
    private JournalArt? art;
    private PracticeHud? hud;
    private PracticeJournal? journal;
    private IDisposable? saves;
    private GameManager? manager;
    private bool active;
    private bool editing, changed, autosave, practiceChanged;
    private int menuFrame = -1;

    private bool Paused => journal is { BlocksGameInput: true } || manager && manager!.isPaused;

    private void Awake() {
        Log.Source = Logger;
        try {
            settings = new Settings(Config);
            tools = new PracticeTools(this, settings);
            height = new HeightGuide(settings);
            training = new Training(settings, height);
            // Clear old cards before the same doorway can finish a Trans-Brew.
            GameManager.SceneTransitionBegan += LeavingRoom;
            Configure();
            MenuInput.Process = ProcessMenu;
            hooks.PatchAll(typeof(SpeedrunGymPlusPlugin).Assembly);
            SceneManager.activeSceneChanged += SceneChanged;
            Config.SettingChanged += SettingChanged;
            active = true;
        } catch (Exception error) {
            Log.Error("Could not start Speedrun Gym Plus", error);
            Stop();
            return;
        }

        try { art = new JournalArt(); }
        catch (Exception error) { Log.Error("Could not load practice artwork", error); }
    }

    private void Start() {
        if (!active) return;
        BindPause();
        saves = SaveStates.Listen(() => ResetRoom(false));
        if (art == null) return;
        try { hud = new PracticeHud(settings, art, training); }
        catch (Exception error) { Log.Error("Could not open the practice display", error); }

        try { journal = new PracticeJournal(settings, training, art, tools, Editing); }
        catch (Exception error) { DisableJournal(error); }
    }

    private void Configure() {
        practiceChanged = false;
        height.Configure();
        training.Configure();
        if (!settings.Enabled.Value) hud?.Clear();
    }

    // Defer disk writes and reconfiguration while a slider is moving or a chapter is toggled.
    private void Editing(bool open) {
        if (editing == open) return;
        editing = open;
        if (open) {
            autosave = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            return;
        }
        // Pending inputs stay visible while inspecting the journal.
        if (active && !(manager && manager!.isPaused)) ResumePractice();
        Config.SaveOnConfigSet = autosave;
        if (active && practiceChanged) Configure();
        SaveChanges();
    }

    // A write failure must leave both the current settings and the journal usable.
    // Keep edits dirty so closing the journal again or quitting retries the write.
    private void SaveChanges() {
        if (!changed) return;
        try {
            Config.Save();
            changed = false;
        } catch (Exception error) {
            Log.Error("Could not save practice settings", error);
        }
    }

    private void SettingChanged(object sender, SettingChangedEventArgs args) {
        var entry = args.ChangedSetting;
        tools.Changed(entry);
        practiceChanged |= settings.AffectsPractice(entry);
        if (editing) changed = true;
        else if (practiceChanged) Configure();
    }

    // InputHandler can run before this component. Process each shortcut at most once per frame.
    private bool ProcessMenu() {
        if (!active || journal == null) return false;
        if (menuFrame != Time.frameCount) {
            menuFrame = Time.frameCount;
            try { journal.Update(); }
            catch (Exception error) { DisableJournal(error); }
        }
        return journal is { BlocksGameInput: true };
    }

    private void DisableJournal(Exception error) {
        Log.Error("Practice menu closed", error);
        var failed = journal;
        journal = null;
        Cleanup(() => failed?.Dispose());
        Editing(false);
    }

    private void Update() {
        if (!active || ProcessMenu() || Paused || !Input.anyKeyDown) return;
        try {
            if (Pressed(settings.TogglePin.Value)) settings.PinEnabled.Value = !settings.PinEnabled.Value;
            else if (Pressed(settings.NextPin.Value)) settings.CyclePin();
            else if (Pressed(settings.ClearShortcut.Value)) tools.Targets.DespawnAll();
            else if (Pressed(settings.SpawnShortcut.Value)) tools.Targets.Spawn();
        } catch (Exception error) { Log.Error(error); }
    }

    private void FixedUpdate() {
        if (active && !Paused && settings.SpeedEnabled.Value) tools.Speed(HeroController.UnsafeInstance);
    }

    private void LateUpdate() {
        if (!active) return;
        var hero = HeroController.UnsafeInstance;
        bool paused = Paused || hero && hero.cState is { isPaused: true };
        try {
            if (!paused && StateMachine.Pending) StateMachine.Tick(Time.timeAsDouble);
            training.Gains.Flush();
            if (!paused && settings.TintEnabled.Value) tools.Tint.Update();
            var ruler = height.Update(hero);
            var speed = paused ? default : tools.Speed(hero);
            hud?.Update(hero, paused, ruler, speed);
        } catch (Exception error) { Log.Error(error); }
    }

    private void LeavingRoom(SceneLoad load) {
        try { journal?.Close(); }
        catch (Exception error) { DisableJournal(error); }
        try { ResetRoom(true); }
        catch (Exception error) { Log.Error("Could not reset practice on room exit", error); }
    }

    private void BindPause() {
        var current = GameManager.UnsafeInstance;
        if (manager == current) return;
        if (manager) manager!.GamePausedChange -= OnPause;
        manager = current;
        if (manager) manager!.GamePausedChange += OnPause;
    }

    private void OnPause(bool paused) {
        if (!paused && !editing) ResumePractice();
        try { journal?.Pause(paused); }
        catch (Exception error) { DisableJournal(error); }
    }

    private void SceneChanged(Scene previous, Scene current) {
        BindPause();
        try {
            art?.Refresh();
            journal?.Pause(manager && manager!.isPaused);
        }
        catch (Exception error) { DisableJournal(error); }
    }

    // Neither a pause nor a same-room restore necessarily recreates the player or
    // the input devices. Clear pending measurements together with their recognizers.
    private static void ResetInputs() {
        InputEvents.Reset();
        WallJumpHook.Reset();
        JumpHook.Reset();
        LandingHook.Reset();
        SpearHook.CancelSelection();
        CircletHook.Reset();
    }

    private void ResumePractice() {
        training.Reset();
        height.ResetInputs();
        ResetInputs();
    }

    private void ResetRoom(bool changingRoom) {
        // Real doorways can finish a technique. A savestate replaces the timeline,
        // so reconnect the streams that remember a previous cast, lift or contact.
        height.Reset(disconnect: !changingRoom);
        if (changingRoom) training.Reset(changingRoom: true);
        else {
            training.Configure(reconnect: true);
            height.Configure();
        }
        ResetInputs();
        hud?.Clear();
        tools.Leave(changingRoom);
    }

    // Unity can destroy the journal canvas before the plugin during shutdown.
    private void OnApplicationQuit() {
        if (active) Stop();
    }

    private void OnDestroy() {
        if (active) Stop();
    }

    private void Stop() {
        active = false;
        MenuInput.Process = null;
        Config.SettingChanged -= SettingChanged;
        GameManager.SceneTransitionBegan -= LeavingRoom;
        SceneManager.activeSceneChanged -= SceneChanged;
        if (manager) manager!.GamePausedChange -= OnPause;
        Cleanup(() => saves?.Dispose());
        Cleanup(CircletHook.Reset);
        Cleanup(() => hooks.UnpatchSelf());
        Cleanup(() => journal?.Dispose());
        Cleanup(() => Editing(false));
        SaveChanges();
        Cleanup(() => hud?.Dispose());
        Cleanup(() => training?.Dispose());
        Cleanup(() => height?.Dispose());
        Cleanup(() => tools?.Dispose());
        Cleanup(() => art?.Dispose());
        Log.Source = null;
    }

    private static void Cleanup(Action action) {
        try { action(); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPatch(typeof(InputHandler), "Update")]
    private static class MenuInput {
        internal static Func<bool>? Process;

        [HarmonyPrefix]
        private static bool ReadGameInput() => Process?.Invoke() != true;
    }
}
