using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu : IDisposable {
    private static readonly KeyCode[] CaptureKeys = (KeyCode[])Enum.GetValues(typeof(KeyCode));
    private static readonly KeyCode[] ModifierKeys = [
        KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftShift, KeyCode.RightShift,
        KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.LeftCommand, KeyCode.RightCommand,
    ];

    private readonly GameObject canvasObject;
    private readonly RectTransform canvasRect;
    private readonly GameObject overlay;
    private readonly RectTransform window;
    private readonly RectTransform sidebar;
    private readonly RectTransform navigation;
    private readonly RectTransform scrollArea;
    private readonly ScrollRect scroll;
    private readonly Text footer;
    private readonly Button closeButton;
    private readonly Button coachingButton;
    private readonly Text coachingLabel;
    private readonly Button launcher;
    private readonly Font font;
    private readonly ConfigEntry<KeyboardShortcut> shortcut;
    private readonly Action<bool> visibilityChanged;
    private readonly List<Tab> tabs = [];
    private readonly List<Selectable> controls = [];
    private readonly List<Selectable> pageControls = [];
    private readonly List<Selectable> focusOrder = [];
    private readonly List<Action> unsubscribe = [];
    private readonly List<Action> opened = [];
    private readonly List<IDisposable> ownedViews = [];
    private readonly List<LayoutElement> fittedBodies = [];
    private readonly List<KeyCode> captureModifiers = new(4);
    private KeyCode toggleKey;
    private KeyCode[] toggleModifiers = [];
    private ConfigEntry<KeyboardShortcut>? capturedEntry;
    private Text? captureLabel;
    private int captureStartedFrame;
    private Tab? selectedTab;
    private Selectable? lastSelection;
    private int screenWidth;
    private int screenHeight;
    private bool launcherVisible;
    private bool disposed;

    internal bool IsOpen { get; private set; }
    internal Font Font => font;
    internal bool IsCapturingShortcut => capturedEntry != null;
    internal int LastCapturedFrame { get; private set; } = -1;
    internal GameObject? InitialSelection => lastSelection && lastSelection!.IsActive() && lastSelection.IsInteractable()
        ? lastSelection.gameObject : selectedTab?.Button.gameObject;

    private sealed class Tab {
        internal readonly RectTransform Content;
        internal readonly Button Button;
        internal readonly Text Label;
        internal readonly GameObject SelectionMark;
        internal TechniquePage? Techniques;
        internal float ScrollPosition = 1f;

        internal Tab(RectTransform content, Button button, Text label, GameObject selectionMark) {
            Content = content;
            Button = button;
            Label = label;
            SelectionMark = selectionMark;
        }
    }

    internal static PracticeMenu Create(ConfigEntry<KeyboardShortcut> shortcut, Action<bool> visibilityChanged) =>
        new(shortcut, visibilityChanged);

    private PracticeMenu(ConfigEntry<KeyboardShortcut> shortcut, Action<bool> visibilityChanged) {
        this.shortcut = shortcut;
        this.visibilityChanged = visibilityChanged;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvasRect = CreateRect("SpeedrunGymMenu", null);
        canvasObject = canvasRect.gameObject;
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        canvasObject.AddComponent<GraphicRaycaster>();
        Object.DontDestroyOnLoad(canvasObject);

        var overlayRect = CreateRect("PracticeOverlay", canvasRect);
        Stretch(overlayRect);
        overlay = overlayRect.gameObject;
        AddImage(overlayRect, new Color(0.015f, 0.022f, 0.024f, 0.78f), true);
        window = CreateRect("PracticeWindow", overlayRect);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        AddImage(window, MenuPalette.Background, true);

        var topRule = CreateRect("Top rule", window);
        topRule.anchorMin = Vector2.up;
        topRule.anchorMax = Vector2.one;
        topRule.offsetMin = new Vector2(0f, -2f);
        topRule.offsetMax = Vector2.zero;
        AddImage(topRule, MenuPalette.Accent, false);

        var title = CreateText("Title", window, "Speedrun Gym", 30, MenuPalette.Text);
        title.fontStyle = FontStyle.Bold;
        SetHeaderRect(title.rectTransform, 22f, 40f, 160f);
        var subtitle = CreateText("Subtitle", window, "Silksong technique coach", 18, MenuPalette.Muted);
        SetHeaderRect(subtitle.rectTransform, 62f, 28f, 28f);
        closeButton = CreateButton(window, "Close", out _);
        var closeRect = (RectTransform)closeButton.transform;
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one;
        closeRect.anchoredPosition = new Vector2(-24f, -24f);
        closeRect.sizeDelta = new Vector2(112f, 44f);
        closeButton.onClick.AddListener(Close);
        controls.Add(closeButton);

        coachingButton = CreateButton(window, "", out coachingLabel);
        var coachingRect = (RectTransform)coachingButton.transform;
        coachingRect.anchorMin = coachingRect.anchorMax = coachingRect.pivot = Vector2.one;
        coachingRect.anchoredPosition = new Vector2(-148f, -24f);
        coachingRect.sizeDelta = new Vector2(184f, 44f);
        controls.Add(coachingButton);

        sidebar = CreateRect("Sections", window);
        sidebar.anchorMin = new Vector2(0f, 0f);
        sidebar.anchorMax = new Vector2(0f, 1f);
        sidebar.pivot = Vector2.zero;
        sidebar.offsetMin = new Vector2(16f, 64f);
        sidebar.offsetMax = new Vector2(236f, -110f);
        navigation = CreateRect("Navigation", sidebar);
        Stretch(navigation);
        var navLayout = navigation.gameObject.AddComponent<VerticalLayoutGroup>();
        navLayout.spacing = 6f;
        navLayout.childControlWidth = true;
        navLayout.childControlHeight = true;
        navLayout.childForceExpandWidth = true;
        navLayout.childForceExpandHeight = false;

        scrollArea = CreateRect("Settings", window);
        scrollArea.anchorMin = Vector2.zero;
        scrollArea.anchorMax = Vector2.one;
        scrollArea.offsetMin = new Vector2(260f, 70f);
        scrollArea.offsetMax = new Vector2(-24f, -110f);
        scroll = scrollArea.gameObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = false;
        scroll.scrollSensitivity = 42f;
        var viewport = CreateRect("Viewport", scrollArea);
        Stretch(viewport, 0f, 0f, 20f, 0f);
        AddImage(viewport, Color.clear, true);
        viewport.gameObject.AddComponent<RectMask2D>();
        scroll.viewport = viewport;
        CreateScrollbar(scroll);

        footer = CreateText("Help", window, "", 17, MenuPalette.Muted);
        footer.rectTransform.anchorMin = Vector2.zero;
        footer.rectTransform.anchorMax = Vector2.right;
        footer.rectTransform.pivot = Vector2.zero;
        footer.rectTransform.offsetMin = new Vector2(28f, 16f);
        footer.rectTransform.offsetMax = new Vector2(-28f, 64f);

        launcher = CreateButton(canvasRect, "Speedrun Gym", out _);
        var launcherRect = (RectTransform)launcher.transform;
        launcherRect.anchorMin = launcherRect.anchorMax = launcherRect.pivot = Vector2.right;
        launcherRect.anchoredPosition = new Vector2(-28f, 28f);
        launcherRect.sizeDelta = new Vector2(186f, 48f);
        launcher.navigation = new Navigation { mode = Navigation.Mode.None };
        launcher.onClick.AddListener(Toggle);
        launcher.gameObject.SetActive(false);
        overlay.SetActive(false);
        shortcut.SettingChanged += OnMenuShortcutChanged;
        UpdateMenuShortcut();
        Resize();
    }

    internal void Update() {
        if (disposed || !canvasObject) return;
        if (screenWidth != Screen.width || screenHeight != Screen.height) Resize();
        var hero = HeroController.UnsafeInstance;
        bool showLauncher = IsOpen || !hero || hero!.cState is { isPaused: true };
        if (showLauncher != launcherVisible) {
            launcherVisible = showLauncher;
            launcher.gameObject.SetActive(showLauncher);
        }

        if (IsCapturingShortcut) {
            CaptureShortcut();
            return;
        }
        if (ShortcutPressed()) {
            Toggle();
            return;
        }
        if (!IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape)) {
            if (!CloseExpandedChoice()) Close();
        } else if (Input.GetKeyDown(KeyCode.Tab)) {
            CloseExpandedChoice();
            MoveFocus(Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
        }
    }

    internal void Toggle() {
        if (disposed || !overlay) return;
        if (IsOpen) {
            Close();
            return;
        }
        IsOpen = true;
        overlay.SetActive(true);
        try {
            visibilityChanged(true);
        } catch {
            IsOpen = false;
            overlay.SetActive(false);
            throw;
        }
        Canvas.ForceUpdateCanvases();
        RefreshTechniqueInputs();
        for (int i = 0; i < opened.Count; i++) opened[i]();
        if (selectedTab != null) LayoutRebuilder.ForceRebuildLayoutImmediate(selectedTab.Content);
        RebuildNavigation();
        var initial = InitialSelection;
        if (EventSystem.current && initial) EventSystem.current.SetSelectedGameObject(initial);
    }

    internal void Close() {
        if (!IsOpen) return;
        CancelCapture();
        CloseExpandedChoice();
        var selected = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
        if (window && selected && selected.transform.IsChildOf(window)) lastSelection = selected.GetComponent<Selectable>();
        IsOpen = false;
        if (overlay) overlay.SetActive(false);
        visibilityChanged(false);
    }

    internal RectTransform AddTab(string title, string description) {
        var content = CreateRect(title, scroll.viewport);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = Vector2.up;
        content.offsetMin = content.offsetMax = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 16f;
        layout.padding = new RectOffset(0, 0, 0, 16);
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var heading = CreateLabelGroup(content, title, description, 26);
        heading.gameObject.AddComponent<LayoutElement>().minHeight = 72f;
        var button = CreateButton(navigation, title, out var label);
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
        label.alignment = TextAnchor.MiddleLeft;
        label.rectTransform.offsetMin = new Vector2(18f, 0f);
        var selectionMark = CreateSelectionMark((RectTransform)button.transform);
        var tab = new Tab(content, button, label, selectionMark);
        tabs.Add(tab);
        controls.Add(button);
        button.onClick.AddListener(() => SelectTab(tab));
        content.gameObject.SetActive(false);
        if (selectedTab == null) SelectTab(tab);
        return content;
    }

    internal void AddNavigationGroup(string title) {
        var label = CreateText("Navigation group", navigation, title, 16, MenuPalette.Muted);
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.LowerLeft;
        label.gameObject.AddComponent<LayoutElement>().preferredHeight = 34f;
    }

    internal void BindCoachingToggle(ConfigEntry<bool> entry) {
        coachingButton.onClick.AddListener(() => entry.Value = !entry.Value);
        Bind(entry, enabled => {
            coachingLabel.text = enabled ? "Coaching on" : "Coaching paused";
            coachingLabel.color = enabled ? MenuPalette.Good : MenuPalette.Almost;
        });
    }

    internal RectTransform AddPerformance(string title, string description) {
        var content = AddTab(title, description);
        return CreateFittedBody(content, "Performance");
    }

    internal void Own(IDisposable view) => ownedViews.Add(view);

    internal void OnOpened(Action refresh) => opened.Add(refresh);

    internal void RefreshNavigation() {
        if (IsOpen) RebuildNavigation();
    }

    private bool CloseExpandedChoice() {
        bool alreadyDismissed = false;
        for (int i = 0; i < controls.Count; i++) {
            if (controls[i] is not PracticeDropdown choice) continue;
            if (!choice.IsExpanded) {
                alreadyDismissed |= choice.LastDismissedFrame == Time.frameCount;
                continue;
            }
            choice.ClosePopup();
            return true;
        }
        return alreadyDismissed;
    }

    private void SelectTab(Tab tab) {
        CancelCapture();
        CloseExpandedChoice();
        if (selectedTab == tab) return;
        if (selectedTab != null) {
            selectedTab.ScrollPosition = scroll.verticalNormalizedPosition;
            selectedTab.Content.gameObject.SetActive(false);
            selectedTab.Button.colors = ButtonColors();
            selectedTab.Label.fontStyle = FontStyle.Normal;
            selectedTab.SelectionMark.SetActive(false);
        }
        selectedTab = tab;
        tab.Button.colors = ButtonColors(MenuPalette.Selected);
        tab.Label.fontStyle = FontStyle.Bold;
        tab.SelectionMark.SetActive(true);
        tab.Content.gameObject.SetActive(true);
        RefreshTechniqueInputs();
        scroll.content = tab.Content;
        scroll.StopMovement();
        LayoutRebuilder.ForceRebuildLayoutImmediate(tab.Content);
        scroll.verticalNormalizedPosition = tab.ScrollPosition;
        lastSelection = tab.Button;
        if (IsOpen) RebuildNavigation();
    }

    private void RebuildNavigation() {
        if (selectedTab == null) return;
        pageControls.Clear();
        focusOrder.Clear();
        focusOrder.Add(coachingButton);
        focusOrder.Add(closeButton);
        for (int i = 0; i < tabs.Count; i++) focusOrder.Add(tabs[i].Button);
        for (int i = 0; i < controls.Count; i++) {
            var control = controls[i];
            if (!control || !control.IsActive() || !control.IsInteractable()
                || !control.transform.IsChildOf(selectedTab.Content)) continue;
            pageControls.Add(control);
            focusOrder.Add(control);
        }

        Selectable? firstControl = pageControls.Count > 0 ? pageControls[0] : null;
        closeButton.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnLeft = coachingButton,
            selectOnDown = firstControl ?? selectedTab.Button,
        };
        coachingButton.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnRight = closeButton,
            selectOnLeft = selectedTab.Button,
            selectOnDown = firstControl ?? selectedTab.Button,
        };
        for (int i = 0; i < tabs.Count; i++) {
            tabs[i].Button.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? tabs[i - 1].Button : closeButton,
                selectOnDown = i + 1 < tabs.Count ? tabs[i + 1].Button : null,
                selectOnRight = firstControl,
            };
        }
        for (int i = 0; i < pageControls.Count; i++) {
            var control = pageControls[i];
            control.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? pageControls[i - 1] : closeButton,
                selectOnDown = i + 1 < pageControls.Count ? pageControls[i + 1] : null,
                // A slider uses horizontal keys to adjust its value when no horizontal link exists.
                selectOnLeft = control is Slider ? null : selectedTab.Button,
            };
        }
        if (selectedTab.Techniques is { } page) ConfigureTechniqueNavigation(page);
    }

    private void MoveFocus(bool backwards) {
        var events = EventSystem.current;
        if (!events || focusOrder.Count == 0) return;
        int current = -1;
        for (int i = 0; i < focusOrder.Count; i++) {
            if (focusOrder[i].gameObject != events.currentSelectedGameObject) continue;
            current = i;
            break;
        }
        if (current < 0 && backwards) current = 0;
        int direction = backwards ? -1 : 1;
        for (int offset = 1; offset <= focusOrder.Count; offset++) {
            int index = (current + direction * offset + focusOrder.Count * 2) % focusOrder.Count;
            var candidate = focusOrder[index];
            if (!candidate || !candidate.IsActive() || !candidate.IsInteractable()) continue;
            events.SetSelectedGameObject(candidate.gameObject);
            return;
        }
    }

    private void Resize() {
        screenWidth = Screen.width;
        screenHeight = Screen.height;
        // The height-matched scaler makes the available reference height constant, including before its first update.
        var available = new Vector2(1080f * screenWidth / Mathf.Max(1, screenHeight), 1080f);
        float width = Mathf.Min(1480f, Mathf.Max(1f, available.x - 48f));
        float height = Mathf.Min(920f, Mathf.Max(1f, available.y - 64f));
        window.sizeDelta = new Vector2(width, height);
        float navWidth = Mathf.Min(212f, width * 0.18f);
        sidebar.offsetMax = new Vector2(navWidth + 16f, -110f);
        scrollArea.offsetMin = new Vector2(navWidth + 40f, 70f);
        for (int i = 0; i < fittedBodies.Count; i++) fittedBodies[i].preferredHeight = height - 296f;
        for (int i = 0; i < tabs.Count; i++)
            if (tabs[i].Techniques is { } page) LayoutTechniquePanes(page);
    }

    private void CreateScrollbar(ScrollRect owner) {
        var track = CreateRect("Scrollbar", (RectTransform)owner.transform);
        track.anchorMin = Vector2.right;
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-8f, 0f);
        track.offsetMax = Vector2.zero;
        AddImage(track, MenuPalette.Control, true);
        var handle = CreateRect("Handle", track);
        Stretch(handle);
        var graphic = AddImage(handle, MenuPalette.Accent, true);
        var bar = track.gameObject.AddComponent<Scrollbar>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.handleRect = handle;
        bar.targetGraphic = graphic;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        owner.verticalScrollbar = bar;
        owner.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private void OnMenuShortcutChanged(object sender, EventArgs args) => UpdateMenuShortcut();

    private void UpdateMenuShortcut() {
        toggleKey = shortcut.Value.MainKey;
        var modifiers = new List<KeyCode>();
        foreach (var modifier in shortcut.Value.Modifiers) modifiers.Add(modifier);
        toggleModifiers = modifiers.ToArray();
        UpdateFooter();
    }

    private bool ShortcutPressed() {
        if (toggleKey == KeyCode.None || !Input.GetKeyDown(toggleKey)) return false;
        for (int i = 0; i < toggleModifiers.Length; i++)
            if (!Input.GetKey(toggleModifiers[i])) return false;
        return true;
    }

    private void BeginCapture(ConfigEntry<KeyboardShortcut> entry, Text label) {
        CancelCapture();
        capturedEntry = entry;
        captureLabel = label;
        captureStartedFrame = Time.frameCount;
        label.text = "Press a shortcut";
        UpdateFooter();
    }

    private void CaptureShortcut() {
        if (Time.frameCount == captureStartedFrame) return;
        if (Input.GetKeyDown(KeyCode.Escape)) {
            CancelCapture();
            return;
        }
        if (!Input.anyKeyDown) return;
        for (int i = 0; i < CaptureKeys.Length; i++) {
            var key = CaptureKeys[i];
            if (key == KeyCode.None || key >= KeyCode.Mouse0 || IsModifier(key) || !Input.GetKeyDown(key)) continue;
            captureModifiers.Clear();
            foreach (var modifier in ModifierKeys)
                if (Input.GetKey(modifier)) captureModifiers.Add(modifier);
            capturedEntry!.Value = new KeyboardShortcut(key, captureModifiers.ToArray());
            CancelCapture();
            return;
        }
    }

    private void CancelCapture() {
        if (capturedEntry == null) return;
        if (captureLabel) captureLabel!.text = FormatShortcut(capturedEntry.Value);
        capturedEntry = null;
        captureLabel = null;
        LastCapturedFrame = Time.frameCount;
        UpdateFooter();
    }

    private void UpdateFooter() {
        if (!footer) return;
        footer.text = IsCapturingShortcut
            ? "Press a key with any modifiers. Escape cancels."
            : shortcut.Value.MainKey == KeyCode.None
                ? "Tab: move focus    Space or Enter: select    Esc: close"
                : $"Tab: move focus    Space or Enter: select    Esc: close    {FormatShortcut(shortcut.Value)}: menu";
    }

    private static bool IsModifier(KeyCode key) {
        for (int i = 0; i < ModifierKeys.Length; i++)
            if (ModifierKeys[i] == key) return true;
        return false;
    }

    private static string FormatShortcut(KeyboardShortcut value) {
        if (value.MainKey == KeyCode.None) return "Unbound";
        var text = new StringBuilder();
        foreach (var modifier in value.Modifiers) text.Append(KeyName(modifier)).Append(" + ");
        return text.Append(KeyName(value.MainKey)).ToString();
    }

    private static string KeyName(KeyCode key) => key switch {
        KeyCode.LeftControl => "Left Ctrl", KeyCode.RightControl => "Right Ctrl",
        KeyCode.LeftShift => "Left Shift", KeyCode.RightShift => "Right Shift",
        KeyCode.LeftAlt => "Left Alt", KeyCode.RightAlt => "Right Alt",
        KeyCode.LeftCommand => "Left Cmd", KeyCode.RightCommand => "Right Cmd",
        KeyCode.Return => "Enter", KeyCode.BackQuote => "Backtick",
        KeyCode.UpArrow => "Up", KeyCode.DownArrow => "Down",
        KeyCode.LeftArrow => "Left", KeyCode.RightArrow => "Right",
        >= KeyCode.Alpha0 and <= KeyCode.Alpha9 => ((int)key - (int)KeyCode.Alpha0).ToString(CultureInfo.InvariantCulture),
        _ => key.ToString(),
    };

    public void Dispose() {
        if (disposed) return;
        try {
            Close();
        } finally {
            disposed = true;
            shortcut.SettingChanged -= OnMenuShortcutChanged;
            foreach (var removeHandler in unsubscribe) removeHandler();
            unsubscribe.Clear();
            try {
                foreach (var view in ownedViews) view.Dispose();
            } finally {
                ownedViews.Clear();
                opened.Clear();
                if (canvasObject) Object.Destroy(canvasObject);
            }
        }
    }
}
