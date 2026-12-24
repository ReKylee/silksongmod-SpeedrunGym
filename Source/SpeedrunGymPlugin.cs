using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Journal;
using SpeedrunGym.Practice;
using SpeedrunGym.Tools;

namespace SpeedrunGym;

[BepInAutoPlugin("io.github.rekylee.speedrungymplus")]
[BepInDependency("org.silksong-modding.assethelper")]
public partial class SpeedrunGymPlugin : BaseUnityPlugin {
    private readonly Harmony hooks = new(Id);
    private PracticeSession session = null!;
    private BeforeHero? early;
    private JournalArt? art;
    private PracticeHud? hud;
    private PracticeJournal? journal;
    private SaveStates? saves;
    private bool active;
    private bool editing, dirty, autosave, reconfigure;
    private int menuFrame = -1;

    internal Settings Settings { get; private set; } = null!;
    internal ActionCapture Actions { get; private set; } = null!;
    internal PracticeTools Tools { get; private set; } = null!;
    internal ManualLogSource Output => Logger;
    internal int PausedFrames { get; private set; }
    internal bool Paused => journal is { BlocksGameInput: true } or { GamePaused: true };

    private void Awake() {
        try {
            session = new PracticeSession(new GameCapabilities(Application.version));
            Settings = new Settings(Config, session);
            Actions = new ActionCapture(session, new PlayerInputs(), Settings);
            Tools = new PracticeTools(this, Settings);
            early = gameObject.AddComponent<BeforeHero>();
            Refresh();
            Runtime.Plugin = this;
            hooks.PatchAll(typeof(SpeedrunGymPlugin).Assembly);
            SceneManager.sceneLoaded += OnScene;
            Config.SettingChanged += SettingChanged;
            active = true;
        } catch (Exception error) {
            Logger.LogError($"Could not start Speedrun Gym Plus: {error.Message}");
            Stop();
        }
    }

    private void Start() {
        if (!active) return;
        try {
            art = new JournalArt();
            hud = new PracticeHud(Settings, session, art);
            session.NoticeReady += hud.Notice;
        } catch (Exception error) { Log.Error("Could not open the practice display", error); }
        try {
            if (art != null) journal = new PracticeJournal(Settings, session, art, Tools, Editing);
        } catch (Exception error) { DisableJournal(error); }
        try {
            saves = new SaveStates(ResetRoom);
            saves.Connect();
        } catch (Exception error) { Log.Error("Savestate integration unavailable", error); }
    }

    private void Editing(bool open) {
        if (editing == open) return;
        editing = open;
        if (open) {
            autosave = Config.SaveOnConfigSet;
            Config.SaveOnConfigSet = false;
            return;
        }
        Config.SaveOnConfigSet = autosave;
        if (active) {
            // Keep hints readable while paused. Closing the journal clears the game's input queues.
            Actions.Reset();
            if (reconfigure) Refresh();
        }
        if (dirty) Config.Save();
        dirty = false;
    }

    private void SettingChanged(object sender, SettingChangedEventArgs args) {
        var entry = args.ChangedSetting;
        Tools.Changed(entry);
        reconfigure |= Settings.Update(entry);
        if (entry == Settings.Enabled) journal?.TrackingChanged();
        if (editing) dirty = true;
        else if (reconfigure) Refresh();
    }

    private void Refresh() {
        reconfigure = false;
        Actions.Configure();
        if (early) early!.enabled = Actions.Running;
        if (!Settings.Enabled.Value) {
            session.ClearFeedback();
            hud?.Clear();
        }
    }

    internal bool ProcessMenu() {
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
            if (ShortcutEditor.Pressed(Settings.TogglePin.Value)) Settings.PinEnabled.Value = !Settings.PinEnabled.Value;
            else if (ShortcutEditor.Pressed(Settings.NextPin.Value)) Settings.CyclePin();
            else if (ShortcutEditor.Pressed(Settings.ClearShortcut.Value)) Tools.DespawnAll();
            else if (ShortcutEditor.Pressed(Settings.SpawnShortcut.Value)) Tools.Spawn();
        } catch (Exception error) { Log.Error(error); }
    }

    private void FixedUpdate() {
        if (active && !Paused && Settings.SpeedEnabled.Value) Tools.SampleSpeed(HeroController.UnsafeInstance);
    }

    private void LateUpdate() {
        if (!active) return;
        var hero = HeroController.UnsafeInstance;
        bool paused = Paused || Time.timeScale <= 0 || hero && hero.cState is { isPaused: true };
        if (paused) PausedFrames++;
        try {
            if (!paused && Actions.Prepare(hero)) Actions.AfterHero(hero, Runtime.Now);
        } catch (Exception error) {
            Log.Error(error);
            Actions.Reset();
        }
        try {
            while (session.TryRead(out var result)) hud?.Show(result);
            Tools.Tint.Update();
            var reading = paused ? default : Tools.Speed(hero);
            hud?.Update(hero, paused, Actions.Running ? Actions.Movement.Ruler : default, reading);
        } catch (Exception error) { Log.Error(error); }
    }

    private void ResetRoom() {
        Actions.Reset();
        Actions.Movement.ClearComparisons();
        session.ClearFeedback();
        hud?.Clear();
        Tools.Leave();
    }

    internal void LeaveScene() {
        try { journal?.Close(); }
        catch (Exception error) { DisableJournal(error); }
        Cleanup(ResetRoom);
    }

    private void OnScene(Scene scene, LoadSceneMode mode) {
        if (mode == LoadSceneMode.Additive) return;
        LeaveScene();
        try { journal?.BindPauseMenu(); }
        catch (Exception error) { DisableJournal(error); }
    }

    private void OnDestroy() {
        if (active) Stop();
    }

    private void Stop() {
        active = false;
        Config.SettingChanged -= SettingChanged;
        SceneManager.sceneLoaded -= OnScene;
        if (early) Destroy(early);
        Cleanup(() => saves?.Dispose());
        Cleanup(() => hooks.UnpatchSelf());
        Cleanup(() => journal?.Dispose());
        Cleanup(() => Editing(false));
        if (hud != null) {
            session.NoticeReady -= hud.Notice;
        }
        Cleanup(() => Actions?.Reset());
        Cleanup(() => Tools?.Dispose());
        Cleanup(() => hud?.Dispose());
        Cleanup(() => art?.Dispose());
        if (Runtime.Plugin == this) Runtime.Plugin = null;
    }

    private static void Cleanup(Action action) {
        try { action(); }
        catch (Exception error) { Log.Error(error); }
    }
}

// Sample just before HeroController (208) can spend a queue or clear an input.
[DefaultExecutionOrder(207)]
internal sealed class BeforeHero : MonoBehaviour {
    private void Update() {
        if (Runtime.Plugin is not { Paused: false } plugin) return;
        var hero = HeroController.UnsafeInstance;
        try {
            if (plugin.Actions.Prepare(hero)) plugin.Actions.BeforeHero(hero, Runtime.Now);
        } catch (Exception error) {
            Log.Error(error);
            plugin.Actions.Reset();
        }
    }
}
