using System;
using System.Collections.Generic;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using SpeedrunGym.Tools;
using UnityEngine;
using UnityEngine.UI;
using Button = UnityEngine.UI.Button;
using Object = UnityEngine.Object;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Owns the pause-menu launcher and journal canvas. The same technique browser serves
/// all technique chapters. Each chapter remembers its own selection and scroll position.
/// </summary>
internal sealed partial class PracticeJournal : IDisposable {
    private const string Title = "Speedrun Gym Plus";
    private readonly Settings settings;
    private readonly Action<bool> visibilityChanged;
    private readonly RectTransform canvas = Layer(Title, 30000, interactive: true);
    private readonly RectTransform overlay, window;
    private readonly CanvasScaler scaler;
    private readonly JournalControls controls;
    private readonly JournalInput input;
    private readonly ShortcutEditor shortcuts;
    private readonly Button launcher;
    private readonly Text tracking, launcherCaption;
    private readonly Image crest, launcherGlyph;
    private readonly Illustrations icons;
    private readonly PromptDevice device = new();
    private readonly OptionPicker options;
    private readonly SettingsPages preferences;
    private readonly TechniqueBrowser browser;
    private readonly List<Chapter> chapters = [];
    private GameManager? manager;
    private Chapter? current;
    private int width, height;
    private bool disposed;

    internal bool IsOpen { get; private set; }
    internal bool BlocksGameInput => input.Active;
    internal bool GamePaused { get; private set; }

    internal PracticeJournal(Settings settings, Training training, JournalArt art, PracticeTools tools,
        Action<bool> visibilityChanged) {
        this.settings = settings;
        this.visibilityChanged = visibilityChanged;
        controls = new JournalControls(art);
        icons = new Illustrations(art);
        try {
            scaler = canvas.GetComponent<CanvasScaler>();
            launcher = controls.ActionButton(canvas, Title, Open, out launcherCaption);
            launcher.navigation = new Navigation { mode = Navigation.Mode.None };
            ((RectTransform)launcher.transform).At(Vector2.up, 22, -22, 232, 48);
            launcherGlyph = Box(launcher.transform, "Controller shortcut").Paint(null, Ivory);
            launcherGlyph.rectTransform.At(Left, 10, 0, 26, 26);
            launcherGlyph.SetVisible(false);

            overlay = Box(canvas, "Journal");
            overlay.Fill();
            overlay.Paint(null, new Color(.015f, .022f, .024f, .78f), true);
            overlay.SetVisible(false);
            window = Box(overlay, "Journal frame");
            window.Frame(art[Motif.Window], true, .96f);
            crest = Box(window, "Crest").Paint(art.Crest, Ivory);
            crest.rectTransform.At(Top, 0, -8, 344, 42);
            controls.Heading(window, Title, 34).rectTransform.TopRow(44, 48, 248);
            var toggle = controls.ActionButton(window, "Tracking", ToggleTracking, out tracking);
            ((RectTransform)toggle.transform).At(Vector2.up, 32, -34, 202, 50);
            var close = controls.Symbol(window, "Close", Motif.Close, Close, out _);
            ((RectTransform)close.transform).At(Vector2.one, -32, -34, 52, 50);

            var footer = art.Text(window, "", 17, Silver, TextAnchor.MiddleCenter);
            footer.rectTransform.At(Bottom, 0, 12, 960, 42);
            shortcuts = new ShortcutEditor(footer);
            input = new JournalInput(canvas, shortcuts);
            options = new OptionPicker(overlay, controls);
            preferences = new SettingsPages(controls, settings, options, shortcuts);

            var bar = Row(window, "Chapters", 4);
            bar.TopRow(100, 56, 30);
            var pages = Box(window, "Pages");
            pages.Fill(34, 170, 34, 62);
            browser = new TechniqueBrowser(pages, settings, training, controls, icons);
            CreateChapters(bar, pages, tools);
            BindPauseMenu();
            settings.Enabled.SettingChanged += TrackingChanged;
        } catch {
            if (manager) manager!.GamePausedChange -= Pause;
            input?.Dispose();
            icons.Dispose();
            Object.Destroy(canvas.gameObject);
            throw;
        }
    }

    private void CreateChapters(RectTransform bar, RectTransform pages, PracticeTools tools) {
        Add("Movement", Category.Movement);
        Add("Combat", Category.Combat);
        Add("Input timing", Category.InputTiming);
        preferences.Tools(Add("Practice tools"), tools, Close);
        preferences.Feedback(Add("Feedback"), tools);
        preferences.Bindings(Add("Shortcuts"));

        RectTransform Add(string name, Category? category = null) {
            int index = chapters.Count;
            var tab = controls.Tab(bar, name, () => Select(chapters[index]));
            tab.Button.Size(0, 54, name.Length + 6);
            var scroll = category.HasValue ? null : new ScrollPane(pages, name, 18);
            var page = scroll?.Root ?? browser.Root;
            page.Fill();
            page.SetVisible(false);
            chapters.Add(new Chapter(tab, page, category));
            return scroll?.Content ?? page;
        }
    }

    /// <summary>
    /// Reconnects the launcher to the current game manager after a scene change.
    /// </summary>
    internal void BindPauseMenu() {
        var source = GameManager.UnsafeInstance;
        if (manager != source) {
            if (manager) manager!.GamePausedChange -= Pause;
            manager = source;
            if (manager) manager!.GamePausedChange += Pause;
        }
        Pause(source && source.isPaused);
    }

    private void Pause(bool paused) {
        GamePaused = paused;
        launcher.SetVisible(!IsOpen && paused);
        if (!paused || IsOpen) return;
        var ui = UIManager._instance;
        var actions = InputHandler.SilentInstance?.inputActions;
        var skin = actions != null && JournalKeys.UsingController && ui && ui.uiButtonSkins
            ? ui.uiButtonSkins.GetButtonSkinFor(actions.MenuExtra) : null;
        launcherGlyph.sprite = skin?.sprite;
        launcherGlyph.preserveAspect = true;
        launcherGlyph.SetVisible(launcherGlyph.sprite);
        launcherCaption.rectTransform.Fill(launcherGlyph.sprite ? 40 : 8, 0, 8);
    }

    private void ToggleTracking() => settings.Enabled.Value = !settings.Enabled.Value;

    private void TrackingChanged(object sender, EventArgs args) {
        if (!IsOpen) return;
        RefreshTracking();
        if (current?.Category != null) browser.RefreshHistory();
    }

    private void RefreshTracking() {
        tracking.color = settings.Enabled.Value ? Jade : Amber;
        tracking.text = settings.Enabled.Value ? "Tracking on" : "Tracking paused";
    }

    private void Open() {
        if (disposed || input.Active) return;
        try {
            controls.Refresh();
            crest.sprite = controls.Art.Crest;
            input.Acquire();
            IsOpen = true;
            visibilityChanged(true);
            launcher.SetVisible(false);
            overlay.SetVisible(true);
            Resize();
            RefreshTracking();
            Select(current ?? chapters[0]);
            icons.Request(browser.RefreshArt);
        } catch {
            Close();
            throw;
        }
    }

    private void Resize() {
        width = Screen.width;
        height = Screen.height;
        float aspect = width / (float)Mathf.Max(1, height);
        scaler.matchWidthOrHeight = aspect < 1.25f ? 0 : 1;
        float available = aspect < 1.25f ? 1920 : aspect * 1080;
        window.At(Center, 0, 0, Mathf.Min(1540, available - 48), 990);
    }

    internal void Close() {
        if (!IsOpen) return;
        IsOpen = false;
        try {
            shortcuts.Cancel();
            options.Close();
            Remember();
            device.Dispose();
            focused = null;
            overlay.SetVisible(false);
            Pause(manager && manager!.isPaused);
        } finally {
            input.Close();
            visibilityChanged(false);
        }
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        try {
            Close();
        } finally {
            settings.Enabled.SettingChanged -= TrackingChanged;
            if (manager) manager!.GamePausedChange -= Pause;
            input.Dispose();
            device.Dispose();
            if (canvas) Object.Destroy(canvas.gameObject);
            icons.Dispose();
        }
    }
}
