using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using SpeedrunGym.Display;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using SpeedrunGym.Tools;
using Object = UnityEngine.Object;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

internal sealed class PracticeJournal : IDisposable {
    private readonly Settings settings;
    private readonly Action<bool> visibilityChanged;
    private readonly RectTransform canvas = Layer("Speedrun Gym Plus", 30000, interactive: true);
    private readonly RectTransform overlay, window;
    private readonly JournalControls controls;
    private readonly JournalInput input;
    private readonly ShortcutEditor shortcuts;
    private readonly Button launcher;
    private readonly Text tracking;
    private readonly Image crest;
    private readonly Illustrations icons;
    private readonly PromptDevice device = new();
    private readonly OptionPicker options;
    private readonly SettingsPages preferences;
    private readonly TechniqueBrowser browser;
    private readonly List<Chapter> tabs = [];
    private readonly List<Selectable> order = [];
    private GameManager? manager;
    private Chapter? current;
    private GameObject? focused;
    private int width, height;
    private bool disposed;
    internal bool IsOpen { get; private set; }
    internal bool BlocksGameInput => input.Active;
    internal bool GamePaused { get; private set; }

    private sealed class Chapter(TabButton tab, RectTransform page, Category? category) {
        internal readonly TabButton Tab = tab;
        internal readonly RectTransform Page = page;
        internal readonly Category? Category = category;
        internal GameObject? Focus;
    }

    internal PracticeJournal(Settings settings, PracticeSession session, JournalArt art, PracticeTools tools,
        Action<bool> visibilityChanged) {
        this.settings = settings;
        this.visibilityChanged = visibilityChanged;
        controls = new JournalControls(art);
        icons = new Illustrations(art);
        try {
            launcher = controls.ActionButton(canvas, "Speedrun Gym Plus", Open, out _);
            launcher.navigation = new Navigation { mode = Navigation.Mode.None };
            ((RectTransform)launcher.transform).At(Vector2.up, 22, -22, 232, 48);

            overlay = Box(canvas, "Journal");
            overlay.Fill();
            overlay.Paint(null, new Color(.015f, .022f, .024f, .78f), true);
            overlay.SetVisible(false);
            window = Box(overlay, "Journal frame");
            window.Frame(art[Motif.Window], true, .96f);
            crest = Box(window, "Crest").Paint(art.Crest, Ivory);
            crest.rectTransform.At(Top, 0, -8, 344, 42);
            controls.Heading(window, "Speedrun Gym Plus", 34).rectTransform.TopRow(44, 48, 248);
            var toggle = controls.ActionButton(window, "Tracking", ToggleTracking, out tracking);
            ((RectTransform)toggle.transform).At(Vector2.up, 32, -34, 202, 50);
            var close = controls.Symbol(window, "Close", Motif.Close, Close, out _);
            ((RectTransform)close.transform).At(Vector2.one, -32, -34, 52, 50);
            var footer = art.Text(window, "", 17, Silver, TextAnchor.MiddleCenter);
            footer.rectTransform.At(Bottom, 0, 12, 960, 42);
            shortcuts = new ShortcutEditor(footer);
            shortcuts.Cancel();
            input = new JournalInput(shortcuts);
            options = new OptionPicker(overlay, controls);
            preferences = new SettingsPages(controls, settings, options, shortcuts);

            var bar = Row(window, "Chapters", 4);
            bar.TopRow(100, 56, 30);
            var pages = Box(window, "Pages");
            pages.Fill(34, 170, 34, 62);
            browser = new TechniqueBrowser(pages, settings, session, controls, icons);
            Add("Movement", Category.Movement);
            Add("Combat", Category.Combat);
            Add("Input timing", Category.InputTiming);
            preferences.Tools(Add("Practice tools"), tools, Close);
            preferences.Feedback(Add("Feedback"), tools);
            preferences.Bindings(Add("Shortcuts"));
            BindPauseMenu();
            settings.Enabled.SettingChanged += TrackingChanged;

            RectTransform Add(string name, Category? category = null) {
                int index = tabs.Count;
                var tab = controls.Tab(bar, name, () => Select(tabs[index]));
                tab.Button.Size(0, 54, name.Length + 6);
                var pane = category.HasValue ? null : new ScrollPane(pages, name, 18);
                var page = pane?.Root ?? browser.Root;
                page.Fill();
                page.SetVisible(false);
                tabs.Add(new Chapter(tab, page, category));
                return pane?.Content ?? page;
            }
        } catch {
            input?.Dispose();
            icons.Dispose();
            Object.Destroy(canvas.gameObject);
            throw;
        }
    }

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
    }

    private void ToggleTracking() {
        settings.Enabled.Value = !settings.Enabled.Value;
    }

    private void TrackingChanged(object sender, EventArgs args) {
        RefreshTracking();
        if (current?.Category != null) browser.RefreshHistory();
    }

    private void RefreshTracking() {
        tracking.color = settings.Enabled.Value ? Jade : Amber;
        tracking.text = settings.Enabled.Value ? "Tracking on" : "Tracking paused";
    }

    internal void Update() {
        input.Advance();
        if (shortcuts.Busy) {
            shortcuts.Capture();
            return;
        }
        bool typing = current?.Category != null && browser.Search.isFocused;
        if (!typing && !options.Open && Pressed(settings.MenuShortcut.Value)) {
            if (IsOpen) Close();
            else Open();
            return;
        }
        if (!IsOpen) return;
        if (Screen.width != width || Screen.height != height) {
            Remember();
            Resize();
            Select(current!);
        }
        if (current?.Category != null && device.Changed()) browser.RefreshBindings();
        if (Input.GetKeyDown(KeyCode.Escape)) {
            if (options.Open) options.Close();
            else if (typing) {
                browser.Search.DeactivateInputField();
                current!.Tab.Button.Select();
            } else Close();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Tab)) MoveFocus(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        if (selected && selected != focused) {
            focused = selected;
            ScrollPane.Reveal(selected!);
        }
    }

    private static bool Pressed(KeyboardShortcut binding) {
        if (binding.MainKey == KeyCode.None || !Input.GetKeyDown(binding.MainKey)) return false;
        foreach (var modifier in binding.Modifiers)
            if (!Input.GetKey(modifier)) return false;
        return true;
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
            preferences.Refresh();
            Select(current ?? tabs[0]);
            icons.Request(browser.RefreshArt);
        } catch {
            Close();
            input.Advance();
            throw;
        }
    }

    private void Resize() {
        width = Screen.width;
        height = Screen.height;
        float aspect = width / (float)Mathf.Max(1, height);
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.matchWidthOrHeight = aspect < 1.25f ? 0 : 1;
        float available = aspect < 1.25f ? 1920 : aspect * 1080;
        window.At(Center, 0, 0, Mathf.Min(1540, available - 48), 990);
    }

    private void Select(Chapter next) {
        shortcuts.Cancel();
        options.Close();
        if (current != null && current != next) {
            Remember();
            current.Tab.Select(false);
            current.Page.SetVisible(false);
        }
        current = next;
        next.Tab.Select(true);
        next.Page.SetVisible(true);
        if (next.Category is { } category) {
            device.Changed();
            browser.Open(category, window.sizeDelta.x - 68);
        } else {
            device.Dispose();
            preferences.Refresh();
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(window);
        if (next.Focus && next.Focus!.activeInHierarchy) EventSystem.current.SetSelectedGameObject(next.Focus);
        else next.Tab.Button.Select();
    }

    private void Remember() {
        if (current == null) return;
        if (current.Category != null) browser.Leave();
        var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        if (selected && selected!.transform.IsChildOf(current.Page)) current.Focus = selected;
    }

    private void MoveFocus(bool reverse) {
        order.Clear();
        var root = options.Open ? options.Root : window;
        root.GetComponentsInChildren(false, order);
        var selected = EventSystem.current.currentSelectedGameObject;
        int start = order.FindIndex(control => control.gameObject == selected);
        if (start < 0 && reverse) start = 0;
        for (int i = 1; i <= order.Count; ++i) {
            int index = (start + (reverse ? -i : i) + order.Count) % order.Count;
            var next = order[index];
            if (!next.IsInteractable() || next.navigation.mode == Navigation.Mode.None) continue;
            next.Select();
            return;
        }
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
