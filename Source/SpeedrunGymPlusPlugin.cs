using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using SpeedrunGym.UI;
using SpeedrunGym.UI.Hud;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Game;
using SpeedrunGym.UI.Journal;
using SpeedrunGym.Practice;
using SpeedrunGym.Tools;

namespace SpeedrunGym;

[BepInAutoPlugin("io.github.rekylee.speedrungymplus")]
[BepInDependency("org.silksong-modding.assethelper")]
public partial class SpeedrunGymPlusPlugin : BaseUnityPlugin {
    private readonly Harmony hooks = new(Id);
    private PracticeSession session = null!;
    private JournalArt? art;
    private PracticeHud? hud;
    private PracticeJournal? journal;
    private SaveStates? saves;
    private bool active;
    private bool editing, dirty, autosave, reconfigure;
    private bool leaving;

    internal Settings Settings { get; private set; } = null!;
    internal GameReader Game { get; private set; } = null!;
    internal PracticeTools Tools { get; private set; } = null!;
    internal ManualLogSource Output => Logger;
    internal int PausedFrames { get; private set; }
    internal bool Paused => journal is { BlocksGameInput: true } or { GamePaused: true };

    private void Awake() {
        try {
            session = new PracticeSession(new GameVersion(Application.version));
            session.Inputs.Connect();
            Settings = new Settings(Config, session);
            Game = new GameReader(session, Settings, extra =>
                hud?.Notice("Jump height", $"{extra:+0.000;-0.000;0.000} units vs regular jump"));
            Tools = new PracticeTools(this, Settings);
            Refresh();
            Runtime.Plugin = this;
            hooks.PatchAll(typeof(SpeedrunGymPlusPlugin).Assembly);
            SceneManager.sceneLoaded += OnScene;
            Config.SettingChanged += SettingChanged;
            active = true;
            AbilitiesChanged();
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
            if (reconfigure) Refresh();
            else Game.Reset();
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

    // Tool changes can raise several notifications before the new equipment is installed.
    internal void AbilitiesChanged() {
        if (active && !IsInvoking(nameof(ApplyAbilities))) Invoke(nameof(ApplyAbilities), 0);
    }

    internal void ApplyAbilities() {
        var hero = HeroController.UnsafeInstance;
        if (!hero || hero.playerData == null || !hero.Config || !ToolItemManager.UnsafeInstance) return;
        var save = hero.playerData;
        var crest = hero.Config;
        Ability available = Ability.None;
        if (save.hasDash) {
            available |= Ability.Dash;
            if (!GlobalSettings.Gameplay.ScuttleCharmTool.IsEquipped) available |= Ability.DownDash;
        }
        if (save.hasWalljump) available |= session.Version.WallJumps(save.hasBrolly);
        if (save.hasBrolly && crest.CanBrolly) available |= Ability.Cloak;
        if (save.hasDoubleJump && crest.CanDoubleJump) available |= Ability.DoubleJump;
        if (crest.CanBind) available |= Ability.Bind;
        if (crest.DownSlashType == HeroControllerConfig.DownSlashTypes.DownSpike) available |= Ability.Downspike;
        if (hero.HasHarpoonDash()) available |= Ability.Clawline;
        if (GlobalSettings.Gameplay.BrollySpikeTool.IsEquipped) available |= Ability.Circlet;
        available |= Bound(AttackToolBinding.Neutral) | Bound(AttackToolBinding.Up) | Bound(AttackToolBinding.Down);
        if (session.Abilities == available) return;
        session.Abilities = available;
        Settings.SelectDefaultPin();
        if (editing) reconfigure = true;
        else Refresh();
    }

    private static Ability Bound(AttackToolBinding slot) {
        var tool = ToolItemManager.GetBoundAttackTool(slot, ToolEquippedReadSource.Active, out var bound);
        if (!tool || bound != slot) return Ability.None;
        if (slot == AttackToolBinding.Neutral && SpearReader.IsSpear(tool)) return Ability.Skill | Ability.Silkspear;
        if (tool!.Type == ToolItemType.Skill) return Ability.Skill;
        return tool.Usage.FsmEventName == "FLEA BREW" ? Ability.FleaBrew : Ability.None;
    }

    private void Refresh() {
        reconfigure = false;
        Game.Configure();
        if (!Settings.Enabled.Value) hud?.Clear();
    }

    internal bool ProcessMenu() {
        if (!active) return false;
        bool keyDown = Input.anyKeyDown;
        if (!keyDown && journal is not { BlocksGameInput: true }) return false;
        try { journal?.Update(); }
        catch (Exception error) { DisableJournal(error); }
        if (journal is { BlocksGameInput: true }) return true;
        if (!keyDown || Paused) return false;
        try {
            if (ShortcutEditor.Pressed(Settings.TogglePin.Value)) Settings.PinEnabled.Value = !Settings.PinEnabled.Value;
            else if (ShortcutEditor.Pressed(Settings.NextPin.Value)) Settings.CyclePin();
            else if (ShortcutEditor.Pressed(Settings.ClearShortcut.Value)) Tools.Targets.DespawnAll();
            else if (ShortcutEditor.Pressed(Settings.SpawnShortcut.Value)) Tools.Targets.Spawn();
        } catch (Exception error) { Log.Error(error); }
        return false;
    }

    private void DisableJournal(Exception error) {
        Log.Error("Practice menu closed", error);
        var failed = journal;
        journal = null;
        Cleanup(() => failed?.Dispose());
        Editing(false);
    }

    private void FixedUpdate() {
        if (active && !Paused && Settings.SpeedEnabled.Value) Tools.Speeds.Sample(HeroController.UnsafeInstance);
    }

    private void LateUpdate() {
        if (!active) return;
        var hero = HeroController.UnsafeInstance;
        bool paused = Paused || Time.timeScale <= 0 || hero && hero.cState is { isPaused: true };
        if (paused) PausedFrames++;
        try {
            Tools.Tint.Update();
            var reading = paused ? default : Tools.Speed(hero);
            hud?.Update(hero, paused, Game.Running ? Game.Height.Ruler : default, reading);
        } catch (Exception error) { Log.Error(error); }
    }

    private void ResetRoom() {
        Game.Reset();
        Game.Height.ClearComparisons();
        AbilitiesChanged();
        hud?.Clear();
        Tools.Leave();
    }

    internal void LeaveScene() {
        leaving = true;
        try { journal?.Close(); }
        catch (Exception error) { DisableJournal(error); }
        Cleanup(ResetRoom);
    }

    private void OnScene(Scene scene, LoadSceneMode mode) {
        if (mode == LoadSceneMode.Additive) return;
        if (!leaving) LeaveScene();
        leaving = false;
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
        CancelInvoke(nameof(ApplyAbilities));
        Cleanup(() => saves?.Dispose());
        Cleanup(() => hooks.UnpatchSelf());
        Cleanup(() => journal?.Dispose());
        Cleanup(() => Editing(false));
        Cleanup(() => Game?.Reset());
        Cleanup(() => session?.Inputs.Dispose());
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
