using System;
using System.Globalization;
using BepInEx.Configuration;
using SpeedrunGym.Source.Menu;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source.Speedometer;

internal enum SpeedometerPosition { BottomRight, BottomLeft }

internal sealed class SpeedometerOverlay : IDisposable {
    private const float RefreshInterval = 0.1f;
    internal ConfigEntry<bool> Enabled { get; }
    internal ConfigEntry<SpeedMeasurement> Measurement { get; }
    internal ConfigEntry<SpeedometerPosition> Position { get; }

    private SpeedTracker speeds;
    private GameObject? canvasObject;
    private RectTransform? panel;
    private Text? caption;
    private Text? currentValue;
    private Text? topValue;
    private float nextRefresh;
    private double displayedCurrent = double.NaN;
    private double displayedTop = double.NaN;
    private bool validSample;
    private bool disposed;

    internal SpeedometerOverlay(ConfigFile config) {
        Enabled = config.Bind("Speedometer", "Show speedometer", false,
            "Show current and top speed in a compact corner readout. Top speed records only while enabled.");
        Measurement = config.Bind("Speedometer", "Measurement", SpeedMeasurement.Horizontal,
            "Horizontal measures left and right movement. Total also includes vertical movement. Both use game units per second.");
        Position = config.Bind("Speedometer", "Position", SpeedometerPosition.BottomRight,
            "Choose a bottom corner for the speed readout.");
        Enabled.SettingChanged += OnSettingsChanged;
        Measurement.SettingChanged += OnSettingsChanged;
        Position.SettingChanged += OnSettingsChanged;
    }

    internal void Sample(HeroController? hero, bool menuOpen) {
        validSample = false;
        if (disposed || !Enabled.Value || menuOpen || Time.timeScale <= 0f
            || !hero || !hero!.isActiveAndEnabled || !hero.rb2d || !hero.rb2d.simulated) {
            speeds.ClearCurrent();
            return;
        }
        var state = hero.cState;
        if (state is null || state.isPaused || state.transitioning || state.dead
            || state.hazardDeath || state.hazardRespawning || state.isInCutsceneMovement
            || state.recoiling || state.recoilFrozen) {
            speeds.ClearCurrent();
            return;
        }

        var velocity = hero.rb2d.linearVelocity;
        validSample = speeds.Observe(velocity.x, velocity.y);
        if (!validSample) speeds.ClearCurrent();
    }

    internal void LateUpdate(HeroController? hero, bool menuOpen) {
        // Capture the final render-frame sample as well as each physics tick.
        Sample(hero, menuOpen);
        if (!validSample) {
            Hide();
            return;
        }
        if (!canvasObject) CreateView();
        if (!canvasObject!.activeSelf) {
            canvasObject.SetActive(true);
            nextRefresh = 0f;
        }

        float now = Time.unscaledTime;
        if (now < nextRefresh) return;
        nextRefresh = now + RefreshInterval;
        var mode = Measurement.Value;
        double current = Math.Round(speeds.Current(mode), 1, MidpointRounding.AwayFromZero);
        double top = Math.Round(speeds.Top(mode), 1, MidpointRounding.AwayFromZero);
        if (current != displayedCurrent) {
            displayedCurrent = current;
            currentValue!.text = FormatSpeed(current);
        }
        if (top != displayedTop) {
            displayedTop = top;
            topValue!.text = FormatSpeed(top);
        }
    }

    internal void ResetTop() {
        speeds.ResetTop();
        displayedTop = double.NaN;
        nextRefresh = 0f;
    }

    internal void Suspend() {
        validSample = false;
        speeds.ClearCurrent();
        Hide();
    }

    private void Hide() {
        if (canvasObject && canvasObject!.activeSelf) canvasObject.SetActive(false);
    }

    private void OnSettingsChanged(object sender, EventArgs args) {
        if (disposed) return;
        nextRefresh = 0f;
        displayedCurrent = displayedTop = double.NaN;
        if (!Enabled.Value) Suspend();
        ApplyPlacement();
        if (caption) caption!.text = Measurement.Value == SpeedMeasurement.Total ? "Total speed" : "Horizontal speed";
    }

    private void CreateView() {
        canvasObject = new GameObject("Speedrun Gym speedometer", typeof(RectTransform));
        canvasObject.SetActive(false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        Object.DontDestroyOnLoad(canvasObject);

        panel = (RectTransform)new GameObject("Readout", typeof(RectTransform)).transform;
        panel.SetParent(canvasObject.transform, false);
        panel.sizeDelta = new Vector2(224f, 76f);
        var backdrop = panel.gameObject.AddComponent<Image>();
        var background = MenuPalette.Background;
        background.a = 0.86f;
        backdrop.color = background;
        backdrop.raycastTarget = false;

        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        caption = Label("Measurement", font, 15, MenuPalette.Muted, 14f, 10f, 124f, 20f);
        currentValue = Label("Current speed", font, 30, MenuPalette.Text, 14f, 28f, 84f, 36f);
        currentValue.alignment = TextAnchor.MiddleRight;
        var units = Label("Units", font, 14, MenuPalette.Muted, 104f, 41f, 28f, 20f);
        units.text = "u/s";
        var topLabel = Label("Top label", font, 14, MenuPalette.Accent, 150f, 12f, 60f, 20f);
        topLabel.text = "Top";
        topLabel.alignment = TextAnchor.UpperRight;
        topValue = Label("Top speed", font, 23, MenuPalette.Accent, 148f, 33f, 62f, 30f);
        topValue.alignment = TextAnchor.MiddleRight;
        var divider = Rect("Divider", 138f, 15f, 1f, 46f).gameObject.AddComponent<Image>();
        divider.color = MenuPalette.Border;
        divider.raycastTarget = false;
        OnSettingsChanged(this, EventArgs.Empty);
    }

    private void ApplyPlacement() {
        if (!panel) return;
        bool left = Position.Value == SpeedometerPosition.BottomLeft;
        panel!.anchorMin = panel.anchorMax = panel.pivot = new Vector2(left ? 0f : 1f, 0f);
        panel.anchoredPosition = new Vector2(left ? 28f : -28f, 28f);
    }

    private Text Label(string name, Font font, int size, Color color, float x, float y, float width, float height) {
        var label = Rect(name, x, y, width, height).gameObject.AddComponent<Text>();
        label.font = font;
        label.fontSize = size;
        label.color = color;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Truncate;
        label.supportRichText = false;
        label.raycastTarget = false;
        return label;
    }

    private RectTransform Rect(string name, float x, float y, float width, float height) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(panel, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static string FormatSpeed(double value) =>
        value.ToString(value >= 10000d ? "0e+0" : value >= 1000d ? "0" : "0.0", CultureInfo.InvariantCulture);

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        Enabled.SettingChanged -= OnSettingsChanged;
        Measurement.SettingChanged -= OnSettingsChanged;
        Position.SettingChanged -= OnSettingsChanged;
        if (canvasObject) Object.Destroy(canvasObject);
        canvasObject = null;
    }
}
