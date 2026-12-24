using System;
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

internal sealed class PluginRuntime : IGameRuntimeContext, IDisposable {
    private readonly Harmony hooks = new(SpeedrunGymPlusPlugin.Id);
    private readonly MonoBehaviour host;
    private readonly ConfigFile config;
    private readonly ManualLogSource logger;
    private PracticeSession session = null!;
    private JournalArt? art;
    private PracticeHud? hud;
    private PracticeJournal? journal;
    private SaveStates? saves;
    private bool active;
    private bool editing, dirty, autosave, reconfigure;
    private bool leaving;

    internal PluginRuntime(MonoBehaviour host, ConfigFile config, ManualLogSource logger) {
        this.host = host;
        this.config = config;
        this.logger = logger;
    }

    public Settings Settings { get; private set; } = null!;
    public GameReader Game { get; private set; } = null!;
    public PracticeTools Tools { get; private set; } = null!;
    public ManualLogSource Output => logger;
    public int PausedFrames { get; private set; }
    public bool Paused => journal is { BlocksGameInput: true } or { GamePaused: true };

    internal void Initialize() {
        try {
            session = new PracticeSession(new GameVersion(Application.version));
            Settings = new Settings(config, session);
            Game = new GameReader(session, Settings, extra =>
                hud?.Notice("Jump height", $"{extra:+0.000;-0.000;0.000} units vs regular jump"));
            Tools = new PracticeTools(host, Settings);
            Refresh();
            Runtime.Context = this;
            hooks.PatchAll(typeof(SpeedrunGymPlusPlugin).Assembly);
            SceneManager.sceneLoaded += OnScene;
            config.SettingChanged += SettingChanged;
            active = true;
            AbilitiesChanged();
        } catch (Exception error) {
            logger.LogError($"Could not start Speedrun Gym Plus: {error.Message}");
            Stop();
        }
    }

    internal void Start() {
        if (!active) return;
        try {
            art = new JournalArt();
            hud = new PracticeHud(Settings, session, art, Game.InputReader);
        } catch (Exception error) { Log.Error("Could not open the practice display", error); }
        try {
            if (art != null) journal = new PracticeJournal(Settings, session, art, Tools, Game.InputReader, Editing);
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
            autosave = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            return;
        }
        config.SaveOnConfigSet = autosave;
        if (active) {
            // Keep hints readable while paused. Closing the journal clears the game's input queues.
            if (reconfigure) Refresh();
            else Game.Reset();
        }
        if (dirty) config.Save();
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
    public void AbilitiesChanged() {
        if (active && !host.IsInvoking(nameof(SpeedrunGymPlusPlugin.ApplyAbilities)))
            host.Invoke(nameof(SpeedrunGymPlusPlugin.ApplyAbilities), 0);
    }

    public void ApplyAbilities() {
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

    public bool ProcessMenu() {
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

    internal void FixedUpdate() {
        if (active && !Paused && Settings.SpeedEnabled.Value) Tools.Speeds.Sample(HeroController.UnsafeInstance);
    }

    internal void LateUpdate() {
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

    public void LeaveScene() {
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

    public void Dispose() {
        if (active) Stop();
    }

    private void Stop() {
        active = false;
        config.SettingChanged -= SettingChanged;
        SceneManager.sceneLoaded -= OnScene;
        host.CancelInvoke(nameof(SpeedrunGymPlusPlugin.ApplyAbilities));
        Cleanup(() => saves?.Dispose());
        Cleanup(() => hooks.UnpatchSelf());
        Cleanup(() => journal?.Dispose());
        Cleanup(() => Editing(false));
        Cleanup(() => Game?.Reset());
        Cleanup(() => Game?.Dispose());
        Cleanup(() => Tools?.Dispose());
        Cleanup(() => hud?.Dispose());
        Cleanup(() => art?.Dispose());
        if (Runtime.Context == this) Runtime.Context = null;
    }

    private static void Cleanup(Action action) {
        try { action(); }
        catch (Exception error) { Log.Error(error); }
    }
}
