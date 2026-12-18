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
    private readonly RectTransform navigation;
    private readonly RectTransform scrollArea;
    private readonly ScrollRect scroll;
    private readonly Text footer;
    private readonly Button closeButton;
    private readonly Button coachingButton;
    private readonly Text coachingLabel;
    private readonly Button launcher;
    private readonly Font font;
    private readonly Font? fallbackFont;
    private readonly JournalArt art;
    private readonly Image crestImage;
    private readonly List<Text> headings = [];
    private Font? displayFont;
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
        internal readonly LayoutElement Size;
        internal TechniquePage? Techniques;
        internal float ScrollPosition = 1f;

        internal Tab(RectTransform content, Button button, Text label, GameObject selectionMark) {
            Content = content;
            Button = button;
            Label = label;
            SelectionMark = selectionMark;
            Size = button.gameObject.AddComponent<LayoutElement>();
            Size.flexibleWidth = 1;
        }
    }

    internal static PracticeMenu Create(ConfigEntry<KeyboardShortcut> shortcut, Action<bool> visibilityChanged, JournalArt art) =>
        new(shortcut, visibilityChanged, art);

    private PracticeMenu(ConfigEntry<KeyboardShortcut> shortcut, Action<bool> visibilityChanged, JournalArt art) {
        this.art = art;
        this.shortcut = shortcut;
        this.visibilityChanged = visibilityChanged;
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        try {
            fallbackFont = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "DejaVu Serif", "Times New Roman" }, 36);
        } catch (Exception) {
            // Some platforms do not expose system fonts. Body text always uses the built-in font.
            fallbackFont = null;
        }
        displayFont = fallbackFont;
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
        JournalArt.Frame(AddImage(window, new Color(1, 1, 1, .95f), true), art.Window);

        var crest = CreateRect("Silk crest", window);
        crest.anchorMin = crest.anchorMax = crest.pivot = new Vector2(.5f, 1);
        crest.anchoredPosition = new Vector2(0, -7);
        crest.sizeDelta = new Vector2(350, 46);
        crestImage = AddImage(crest, MenuPalette.Text, false);
        crestImage.preserveAspect = true;
        crestImage.sprite = art.Wings;
        var title = CreateText("Title", window, "Speedrun Gym", 34, MenuPalette.Text);
        SetHeaderRect(title.rectTransform, 44f, 48f, 28f);
        title.alignment = TextAnchor.MiddleCenter;
        closeButton = CreateIconButton(window, "Close menu", art.Close);
        var closeRect = (RectTransform)closeButton.transform;
        closeRect.anchorMin = closeRect.anchorMax = closeRect.pivot = Vector2.one;
        closeRect.anchoredPosition = new Vector2(-34f, -39f);
        closeRect.sizeDelta = new Vector2(54f, 50f);
        closeButton.onClick.AddListener(Close);
        controls.Add(closeButton);

        coachingButton = CreateButton(window, "", out coachingLabel);
        var coachingRect = (RectTransform)coachingButton.transform;
        coachingRect.anchorMin = coachingRect.anchorMax = coachingRect.pivot = Vector2.up;
        coachingRect.anchoredPosition = new Vector2(34f, -39f);
        coachingRect.sizeDelta = new Vector2(214f, 50f);
        controls.Add(coachingButton);

        navigation = CreateRect("Chapters", window);
        SetHeaderRect(navigation, 102, 54, 28);
        var navLayout = navigation.gameObject.AddComponent<HorizontalLayoutGroup>();
        navLayout.spacing = 5;
        navLayout.childControlWidth = navLayout.childControlHeight = true;
        navLayout.childForceExpandWidth = navLayout.childForceExpandHeight = true;

        scrollArea = CreateRect("Settings", window);
        scrollArea.anchorMin = Vector2.zero;
        scrollArea.anchorMax = Vector2.one;
        scrollArea.offsetMin = new Vector2(34f, 62f);
        scrollArea.offsetMax = new Vector2(-14f, -176f);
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
        launcherRect.anchorMin = launcherRect.anchorMax = launcherRect.pivot = Vector2.up;
        launcherRect.anchoredPosition = new Vector2(22f, -22f);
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
        bool showLauncher = !IsOpen && hero && hero!.cState is { isPaused: true };
        if (showLauncher != launcherVisible) {
            launcherVisible = showLauncher;
            launcher.gameObject.SetActive(showLauncher);
        }

        if (IsCapturingShortcut) {
            CaptureShortcut();
            return;
        }
        if (ShortcutPressed() && !(IsOpen && selectedTab?.Techniques?.Search.isFocused == true)) {
            Toggle();
            return;
        }
        if (!IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape)) {
            if (selectedTab?.Techniques?.Search is { isFocused: true } search) {
                search.DeactivateInputField();
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(selectedTab.Button.gameObject);
            } else if (!CloseExpandedChoice()) Close();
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
        try {
            var nativeFont = art.RefreshMenu(crestImage);
            displayFont = nativeFont ? nativeFont : fallbackFont;
            foreach (var heading in headings) heading.font = displayFont ? displayFont! : font;
        } catch (Exception exception) {
            Log.Warning($"Could not read menu decorations. {exception.Message}");
        }
        IsOpen = true;
        launcher.gameObject.SetActive(false);
        launcherVisible = false;
        overlay.SetActive(true);
        try {
            visibilityChanged(true);
        } catch {
            IsOpen = false;
            overlay.SetActive(false);
            throw;
        }
        FitTabs();
        art.Techniques.Load(RefreshTechniqueArt);
        Canvas.ForceUpdateCanvases();
        for (int i = 0; i < opened.Count; i++) opened[i]();
        if (selectedTab != null) LayoutRebuilder.ForceRebuildLayoutImmediate(selectedTab.Content);
        RefreshPage();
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

    internal RectTransform AddTab(string title) {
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
        var button = CreateMenuItem(navigation, title, out var label);
        headings.Add(label);
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.resizeTextForBestFit = false;
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(.5f, .5f);
        label.rectTransform.anchoredPosition = Vector2.zero;
        var selectionMark = CreateSelectionMark(label);
        var tab = new Tab(content, button, label, selectionMark);
        tabs.Add(tab);
        controls.Add(button);
        button.onClick.AddListener(() => SelectTab(tab));
        content.gameObject.SetActive(false);
        if (selectedTab == null) SelectTab(tab);
        return content;
    }

    internal void BindCoachingToggle(ConfigEntry<bool> entry) {
        coachingButton.onClick.AddListener(() => entry.Value = !entry.Value);
        Bind(entry, enabled => {
            coachingLabel.text = enabled ? "Coaching on" : "Coaching paused";
            coachingLabel.color = enabled ? MenuPalette.Good : MenuPalette.Almost;
        });
    }

    internal RectTransform AddPerformance(string title) {
        var content = AddTab(title);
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
            if (tab == resultsTab && selectedTab.Techniques?.Selected is { } drill) performance?.SelectTechnique(drill.Definition);
            selectedTab.ScrollPosition = scroll.verticalNormalizedPosition;
            selectedTab.Content.gameObject.SetActive(false);
            selectedTab.Button.colors = ButtonColors(MenuPalette.Muted);
            selectedTab.SelectionMark.SetActive(false);
        }
        selectedTab = tab;
        tab.Button.colors = ButtonColors(MenuPalette.Accent);
        tab.SelectionMark.SetActive(true);
        tab.Content.gameObject.SetActive(true);
        scroll.content = tab.Content;
        scroll.StopMovement();
        LayoutRebuilder.ForceRebuildLayoutImmediate(tab.Content);
        scroll.verticalNormalizedPosition = tab.ScrollPosition;
        lastSelection = tab.Button;
        if (IsOpen) RefreshPage();
    }

    private void RefreshPage() {
        if (selectedTab?.Techniques is { } page) RefreshTechniquePage(page);
        else RebuildNavigation();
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
            selectOnDown = selectedTab.Button,
        };
        coachingButton.navigation = new Navigation {
            mode = Navigation.Mode.Explicit,
            selectOnRight = closeButton,
            selectOnLeft = selectedTab.Button,
            selectOnDown = selectedTab.Button,
        };
        for (int i = 0; i < tabs.Count; i++) {
            tabs[i].Button.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = i > 0 ? tabs[i - 1].Button : coachingButton,
                selectOnRight = i + 1 < tabs.Count ? tabs[i + 1].Button : closeButton,
                selectOnUp = coachingButton,
                selectOnDown = firstControl,
            };
        }
        for (int i = 0; i < pageControls.Count; i++) {
            var control = pageControls[i];
            control.navigation = new Navigation {
                mode = Navigation.Mode.Explicit,
                selectOnUp = i > 0 ? pageControls[i - 1] : selectedTab.Button,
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

    private void FitTabs() {
        // Measure the live font once per open or resize. Short titles leave room for longer ones.
        const int sideSpace = 28;
        float available = window.sizeDelta.x - 56 - 5 * (tabs.Count - 1);
        for (int size = 22; size >= 12; size--) {
            float required = 0;
            foreach (var tab in tabs) {
                tab.Label.fontSize = size;
                float width = Mathf.Ceil(tab.Label.preferredWidth);
                tab.Label.rectTransform.sizeDelta = new Vector2(width, 54);
                tab.Size.preferredWidth = width + 2 * sideSpace;
                required += tab.Size.preferredWidth;
            }
            if (required <= available) break;
        }
    }

    private void Resize() {
        screenWidth = Screen.width;
        screenHeight = Screen.height;
        // The height-matched scaler makes the available reference height constant, including before its first update.
        float aspect = screenWidth / (float)Mathf.Max(1, screenHeight);
        canvasObject.GetComponent<CanvasScaler>().matchWidthOrHeight = aspect < 1.2f ? 0 : 1;
        var available = new Vector2(aspect < 1.2f ? 1920 : 1080f * aspect, 1080f);
        float width = Mathf.Min(1520f, Mathf.Max(1f, available.x - 48f));
        float height = Mathf.Min(990f, Mathf.Max(1f, available.y - 64f));
        window.sizeDelta = new Vector2(width, height);
        if (IsOpen) FitTabs();
        for (int i = 0; i < fittedBodies.Count; i++) fittedBodies[i].preferredHeight = height - 254f;
        for (int i = 0; i < tabs.Count; i++)
            if (tabs[i].Techniques is { } page) LayoutTechniquePanes(page);
    }

    private void CreateScrollbar(ScrollRect owner, bool slim = false) {
        var track = CreateRect("Scrollbar", (RectTransform)owner.transform);
        track.anchorMin = Vector2.right;
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(slim ? -ListGutter : -8f, 0f);
        track.offsetMax = Vector2.zero;
        AddImage(track, slim ? Color.clear : MenuPalette.Control, true);
        var handle = CreateRect("Handle", track);
        Stretch(handle);
        var thumb = handle;
        if (slim) {
            // Keep the full gutter draggable while the visible thumb is only four pixels wide.
            thumb = CreateRect("Thumb", handle);
            Stretch(thumb, 6, 0, 6);
        }
        var graphic = AddImage(thumb, MenuPalette.Accent, true);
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
        footer.alignment = TextAnchor.MiddleCenter;
        footer.text = IsCapturingShortcut ? "Press a key or chord      Esc   Cancel"
            : "Tab   Next control        Space   Select        Esc   Close";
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
                if (fallbackFont) Object.Destroy(fallbackFont);
            }
        }
    }
}
