using System;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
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
    private bool active;
    private bool editing, changed, autosave, trackingChanged;
    private int menuFrame = -1;

    private bool Paused => journal is { BlocksGameInput: true } or { GamePaused: true };

    private void Awake() {
        Log.Source = Logger;
        try {
            settings = new Settings(Config);
            tools = new PracticeTools(this, settings);
            height = new HeightGuide(settings);
            training = new Training(settings, height);
            height.StepGain += gain => hud?.Notice("Jump height", $"{gain:+0.000;-0.000;0.000} units vs regular jump");
            // Clear old cards before the same doorway can finish a Trans-Brew.
            GameManager.SceneTransitionBegan += LeavingRoom;
            // Register takeoff measurements before techniques that use the same launch.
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
        saves = SaveStates.Listen(() => ResetRoom(false));
        if (art == null) return;
        try {
            hud = new PracticeHud(settings, art);
            training.Recorded += hud.Show;
        } catch (Exception error) { Log.Error("Could not open the practice display", error); }

        try { journal = new PracticeJournal(settings, training, art, tools, Editing); }
        catch (Exception error) { DisableJournal(error); }
    }

    private void Configure() {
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
        // Keep pending inputs visible while paused. Menu frames must not count toward a delay.
        training.Reset();
        Config.SaveOnConfigSet = autosave;
        if (!changed) return;
        changed = false;
        Config.Save();
        if (active) ApplySettings();
    }

    private void SettingChanged(object sender, SettingChangedEventArgs args) {
        var entry = args.ChangedSetting;
        tools.Changed(entry);
        trackingChanged |= settings.AffectsTracking(entry);
        if (editing) changed = true;
        else if (trackingChanged || entry == settings.PinId || entry == settings.PinEnabled) ApplySettings();
    }

    private void ApplySettings() {
        if (trackingChanged) Configure();
        else training.SelectPin();
        trackingChanged = false;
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
            else if (Pressed(settings.ClearShortcut.Value)) tools.DespawnAll();
            else if (Pressed(settings.SpawnShortcut.Value)) tools.Spawn();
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
            if (settings.TintEnabled.Value) tools.Tint.Update();
            var ruler = height.Update(hero);
            var speed = paused ? default : tools.Speed(hero);
            hud?.Update(hero, paused, ruler, speed, training.Done, training.Direction);
        } catch (Exception error) { Log.Error(error); }
    }

    private void LeavingRoom(SceneLoad load) {
        try { journal?.Close(); }
        catch (Exception error) { DisableJournal(error); }
        try { ResetRoom(true); }
        catch (Exception error) { Log.Error("Could not reset practice on room exit", error); }
    }

    private void SceneChanged(Scene previous, Scene current) {
        try {
            art?.Refresh();
            journal?.BindPauseMenu();
        }
        catch (Exception error) { DisableJournal(error); }
    }

    private void ResetRoom(bool changingRoom) {
        training.Reset(changingRoom);
        height.Reset();
        hud?.Clear();
        tools.Leave();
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
        Cleanup(() => saves?.Dispose());
        Cleanup(CircletHook.Reset);
        Cleanup(() => hooks.UnpatchSelf());
        Cleanup(() => journal?.Dispose());
        Cleanup(() => Editing(false));
        Cleanup(() => training?.Dispose());
        Cleanup(() => height?.Dispose());
        Cleanup(() => tools?.Dispose());
        Cleanup(() => hud?.Dispose());
        Cleanup(() => art?.Dispose());
        Log.Source = null;
    }

    private static void Cleanup(Action action) {
        try { action(); }
        catch (Exception error) { Log.Error(error); }
    }

    [HarmonyPatch(typeof(InputHandler), nameof(InputHandler.Update))]
    private static class MenuInput {
        internal static Func<bool>? Process;

        [HarmonyPrefix]
        private static bool ReadGameInput() => Process?.Invoke() != true;
    }
}
