using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu {
    internal RectTransform AddGroup(RectTransform parent, string title, string description = "") {
        var group = CreateRect(title, parent);
        AddImage(group, MenuPalette.Surface, false);
        var layout = group.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 18, 18);
        layout.spacing = 12f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        CreateLabelGroup(group, title, description, 22);
        return group;
    }

    internal (RectTransform, RectTransform) AddColumns(RectTransform parent) {
        var pair = CreateActionRow(parent);
        pair.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.UpperLeft;
        RectTransform Column() {
            var column = CreateRect("Column", pair);
            var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 16;
            var size = column.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 0;
            size.flexibleWidth = 1;
            return column;
        }
        return (Column(), Column());
    }

    internal Text AddNotice(RectTransform parent, string text) =>
        CreateText("Notice", parent, text, 18, MenuPalette.Muted);

    internal void AddToggle(RectTransform parent, string title, string description, ConfigEntry<bool> entry) {
        var row = CreateRow(parent, title, description, out var host);
        var toggleRect = CreateRect(title, host);
        Stretch(toggleRect);
        var background = AddImage(toggleRect, Color.white, true);
        var indicatorRect = CreateRect("Enabled", toggleRect);
        indicatorRect.anchorMin = Vector2.zero;
        indicatorRect.anchorMax = Vector2.up;
        indicatorRect.offsetMin = new Vector2(0f, 8f);
        indicatorRect.offsetMax = new Vector2(3f, -8f);
        var indicator = AddImage(indicatorRect, MenuPalette.Accent, false);
        var label = CreateText("Value", toggleRect, "", 20, MenuPalette.Text);
        Stretch(label.rectTransform, 16f, 0f, 16f, 0f);
        label.alignment = TextAnchor.MiddleCenter;
        var toggle = toggleRect.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = background;
        toggle.graphic = indicator;
        toggle.colors = ButtonColors();
        RegisterControl(toggle, row);
        toggle.onValueChanged.AddListener(value => {
            CancelCapture();
            entry.Value = value;
        });
        Bind(entry, value => {
            toggle.SetIsOnWithoutNotify(value);
            label.text = value ? "On" : "Off";
            label.color = value ? MenuPalette.Good : MenuPalette.Muted;
        });
    }

    internal void AddChoice<T>(RectTransform parent, string title, string description,
        ConfigEntry<T> entry, string[] labels, T[] values) {
        if (labels.Length == 0 || labels.Length != values.Length)
            throw new ArgumentException("Each choice needs a label and a value.", nameof(labels));
        var row = CreateRow(parent, title, description, out var host);
        if (values.Length == 2) {
            var pair = CreateActionRow(host);
            Stretch(pair);
            for (int i = 0; i < values.Length; i++) {
                T option = values[i];
                var button = CreateButton(pair, labels[i], out var label);
                var size = button.gameObject.AddComponent<LayoutElement>();
                size.preferredHeight = 46;
                size.preferredWidth = 0;
                var mark = CreateSelectionMark((RectTransform)button.transform);
                RegisterControl(button, row);
                button.onClick.AddListener(() => entry.Value = option);
                Bind(entry, value => {
                    bool active = EqualityComparer<T>.Default.Equals(value, option);
                    mark.SetActive(active);
                    label.color = active ? MenuPalette.Accent : MenuPalette.Muted;
                    button.colors = ButtonColors(active ? MenuPalette.Selected : Color.clear);
                });
            }
            return;
        }
        var dropdown = PracticeDropdown.Create(host, font);
        var options = new List<Dropdown.OptionData>(labels.Length);
        foreach (string label in labels) options.Add(new Dropdown.OptionData(label));
        dropdown.AddOptions(options);
        RegisterControl(dropdown, row);
        dropdown.onValueChanged.AddListener(index => {
            CancelCapture();
            entry.Value = values[index];
        });
        Bind(entry, value => {
            for (int i = 0; i < values.Length; i++) {
                if (!EqualityComparer<T>.Default.Equals(value, values[i])) continue;
                dropdown.SetValueWithoutNotify(i);
                return;
            }
            dropdown.captionText.text = "Custom";
        });
    }

    internal void AddSlider(RectTransform parent, string title, string description,
        ConfigEntry<float> entry, float min, float max, string unit) {
        var row = CreateRow(parent, title, description, out var host, 64f);
        float scale = max - min <= 20f ? 10f : 1f;
        var slider = CreateSlider(host, min * scale, max * scale, out var label);
        RegisterControl(slider, row);
        slider.onValueChanged.AddListener(value => {
            CancelCapture();
            entry.Value = value / scale;
        });
        Bind(entry, value => {
            slider.SetValueWithoutNotify(value * scale);
            label.text = value.ToString(scale > 1f ? "0.0" : "0.#", CultureInfo.InvariantCulture) + " " + unit;
        });
    }

    internal void AddShortcut(RectTransform parent, string title, string description,
        ConfigEntry<KeyboardShortcut> entry, bool allowClear = true) {
        var row = CreateRow(parent, title, description, out var host, 56f);
        var button = CreateButton(host, "", out var label);
        var buttonRect = (RectTransform)button.transform;
        buttonRect.anchorMin = Vector2.up;
        buttonRect.anchorMax = Vector2.one;
        buttonRect.pivot = Vector2.up;
        buttonRect.offsetMin = new Vector2(0f, -56f);
        buttonRect.offsetMax = new Vector2(allowClear ? -54 : 0, 0);
        label.fontSize = 18;
        RegisterControl(button, row);
        button.onClick.AddListener(() => BeginCapture(entry, label));

        Button? clear = null;
        if (allowClear) {
            clear = CreateButton(host, "×", out var clearLabel);
            clearLabel.fontSize = 26;
            var clearRect = (RectTransform)clear.transform;
            clearRect.anchorMin = clearRect.anchorMax = clearRect.pivot = Vector2.right;
            clearRect.anchoredPosition = Vector2.zero;
            clearRect.sizeDelta = new Vector2(48f, 56f);
            RegisterControl(clear, row);
            clear.onClick.AddListener(() => {
                CancelCapture();
                entry.Value = KeyboardShortcut.Empty;
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(button.gameObject);
            });
        }
        Bind(entry, value => {
            if (!ReferenceEquals(capturedEntry, entry)) label.text = FormatShortcut(value);
            if (!clear || clear!.interactable == (value.MainKey != KeyCode.None)) return;
            clear.interactable = value.MainKey != KeyCode.None;
            if (IsOpen) RebuildNavigation();
        });
    }

    internal void AddColor(RectTransform parent, string title, string description, ConfigEntry<Color> entry) {
        CreateRow(parent, title, description, out var host, 48f);
        var previewRect = CreateRect("TintPreview", host);
        Stretch(previewRect, 0f, 8f, 0f, 8f);
        var preview = AddImage(previewRect, entry.Value, false);
        var sliders = new Slider[4];
        var labels = new Text[4];
        string[] names = ["Red", "Green", "Blue", "Strength"];
        for (int channel = 0; channel < names.Length; channel++) {
            int currentChannel = channel;
            var channelRow = CreateRow(parent, names[channel], "", out var sliderHost, 58f);
            sliders[channel] = CreateSlider(sliderHost, 0f, 100f, out labels[channel]);
            RegisterControl(sliders[channel], channelRow);
            sliders[channel].onValueChanged.AddListener(value => {
                CancelCapture();
                var color = entry.Value;
                color[currentChannel] = value / 100f;
                entry.Value = color;
            });
        }
        Bind(entry, color => {
            preview.color = new Color(color.r, color.g, color.b, 1f);
            for (int channel = 0; channel < sliders.Length; channel++) {
                sliders[channel].SetValueWithoutNotify(color[channel] * 100f);
                labels[channel].text = (color[channel] * 100f).ToString("0", CultureInfo.InvariantCulture) + "%";
            }
        });
    }

    internal Button AddButton(RectTransform parent, string title, Action action, bool closeOnClick = false) {
        var button = CreateButton(parent, title, out _);
        var rect = (RectTransform)button.transform;
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 48f;
        RegisterControl(button, rect);
        button.onClick.AddListener(() => {
            CancelCapture();
            if (closeOnClick) Close();
            try {
                action();
            } catch (Exception exception) {
                Log.Error("Could not run practice action", exception);
            }
        });
        return button;
    }

    private void Bind<T>(ConfigEntry<T> entry, Action<T> apply) {
        apply(entry.Value);
        EventHandler handler = (_, _) => {
            if (!disposed && canvasObject) apply(entry.Value);
        };
        entry.SettingChanged += handler;
        unsubscribe.Add(() => entry.SettingChanged -= handler);
    }

    private RectTransform CreateRow(RectTransform parent, string title, string description,
        out RectTransform host, float controlHeight = 48f) {
        var row = CreateRect(title, parent);
        var layout = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 20f;
        layout.padding = new RectOffset(0, 0, 4, 4);
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        var label = CreateLabelGroup(row, title, description, 20);
        var labelSize = label.gameObject.AddComponent<LayoutElement>();
        labelSize.minWidth = 80f;
        labelSize.flexibleWidth = 1f;
        host = CreateRect("Control", row);
        var controlSize = host.gameObject.AddComponent<LayoutElement>();
        controlSize.minWidth = 176f;
        controlSize.preferredWidth = 270f;
        controlSize.preferredHeight = controlHeight;
        return row;
    }

    private RectTransform CreateLabelGroup(RectTransform parent, string title, string description, int titleSize) {
        var group = CreateRect(title, parent);
        var layout = group.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var heading = CreateText("Label", group, title, titleSize, MenuPalette.Text);
        if (titleSize > 20) heading.fontStyle = FontStyle.Bold;
        if (!string.IsNullOrWhiteSpace(description)) CreateText("Description", group, description, 18, MenuPalette.Muted);
        return group;
    }

    private Slider CreateSlider(RectTransform parent, float min, float max, out Text label) {
        label = CreateText("Value", parent, "", 18, MenuPalette.Text);
        label.alignment = TextAnchor.UpperRight;
        label.rectTransform.anchorMin = Vector2.up;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.pivot = Vector2.up;
        label.rectTransform.offsetMin = new Vector2(0f, -28f);
        label.rectTransform.offsetMax = Vector2.zero;
        var rect = CreateRect("Slider", parent);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.right;
        rect.pivot = Vector2.zero;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = new Vector2(0f, 28f);
        AddImage(rect, Color.clear, true);
        var track = CreateRect("Track", rect);
        track.anchorMin = new Vector2(0f, 0.5f);
        track.anchorMax = new Vector2(1f, 0.5f);
        track.sizeDelta = new Vector2(-16f, 4f);
        AddImage(track, MenuPalette.Border, false);
        var fill = CreateRect("Fill", track);
        Stretch(fill);
        AddImage(fill, MenuPalette.Accent, false);
        var handleArea = CreateRect("HandleArea", rect);
        Stretch(handleArea, 8f, 0f, 8f, 0f);
        var handle = CreateRect("Handle", handleArea);
        handle.anchorMin = Vector2.zero;
        handle.anchorMax = Vector2.up;
        handle.sizeDelta = new Vector2(16f, 0f);
        var handleImage = AddImage(handle, Color.white, true);
        var slider = rect.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = true;
        slider.colors = ButtonColors(MenuPalette.Accent);
        return slider;
    }

    private Button CreateButton(RectTransform parent, string title, out Text label) {
        var rect = CreateRect(title.Length == 0 ? "Button" : title, parent);
        var image = AddImage(rect, Color.white, true);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = ButtonColors();
        label = CreateText("Label", rect, title, 20, MenuPalette.Text);
        Stretch(label.rectTransform, 12f, 0f, 12f, 0f);
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = 20;
        return button;
    }

    internal void RegisterControl(Selectable control, RectTransform row) {
        controls.Add(control);
        var visibility = control.gameObject.AddComponent<PracticeMenuFocus>();
        visibility.Initialize(row.GetComponentInParent<ScrollRect>(true) ?? scroll, row);
    }

    private Text CreateText(string name, RectTransform parent, string value, int size, Color color) {
        var rect = CreateRect(name, parent);
        var text = rect.gameObject.AddComponent<Text>();
        text.font = size >= 22 && displayFont ? displayFont! : font;
        text.fontSize = size;
        text.color = color;
        text.text = value;
        text.alignment = TextAnchor.UpperLeft;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.supportRichText = false;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform CreateRect(string name, RectTransform? parent) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        if (parent) rect.SetParent(parent, false);
        return rect;
    }

    private static Image AddImage(RectTransform rect, Color color, bool raycastTarget) {
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycastTarget;
        return image;
    }

    private static void Stretch(RectTransform rect, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static void SetHeaderRect(RectTransform rect, float top, float height, float right) {
        rect.anchorMin = rect.pivot = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(28f, -top - height);
        rect.offsetMax = new Vector2(-right, -top);
    }

    private static GameObject CreateSelectionMark(RectTransform parent) {
        var mark = CreateRect("Selected", parent);
        mark.anchorMin = Vector2.zero;
        mark.anchorMax = Vector2.right;
        mark.offsetMin = new Vector2(8f, 0f);
        mark.offsetMax = new Vector2(-8f, 2f);
        AddImage(mark, MenuPalette.Accent, false);
        mark.gameObject.SetActive(false);
        return mark.gameObject;
    }

    internal static ColorBlock ButtonColors(Color? normal = null) => new() {
        normalColor = normal ?? MenuPalette.Control,
        highlightedColor = new Color(0.29f, 0.29f, 0.28f, 1f),
        pressedColor = new Color(0.34f, 0.32f, 0.28f, 1f),
        selectedColor = new Color(0.29f, 0.29f, 0.28f, 1f),
        disabledColor = MenuPalette.Surface,
        colorMultiplier = 1f,
        fadeDuration = 0.08f,
    };
}

internal sealed class PracticeMenuFocus : MonoBehaviour, ISelectHandler {
    private ScrollRect scroll = null!;
    private RectTransform row = null!;
    private readonly Vector3[] corners = new Vector3[4];

    internal void Initialize(ScrollRect scroll, RectTransform row) {
        this.scroll = scroll;
        this.row = row;
    }

    public void OnSelect(BaseEventData eventData) {
        if (eventData is PointerEventData) return;
        Reveal();
    }

    internal void Reveal() {
        if (!scroll || !scroll.content || !scroll.viewport || !row) return;
        Canvas.ForceUpdateCanvases();
        // A dropdown can still own its fading popup when focus returns to the caption.
        // Only the control row belongs in this viewport's focus calculation.
        row.GetWorldCorners(corners);
        float bottom = float.PositiveInfinity;
        float top = float.NegativeInfinity;
        for (int i = 0; i < corners.Length; i++) {
            float y = scroll.viewport.InverseTransformPoint(corners[i]).y;
            bottom = Mathf.Min(bottom, y);
            top = Mathf.Max(top, y);
        }
        var viewport = scroll.viewport.rect;
        float adjustment = top > viewport.yMax ? viewport.yMax - top
            : bottom < viewport.yMin ? viewport.yMin - bottom : 0f;
        if (Mathf.Approximately(adjustment, 0f)) return;
        scroll.StopMovement();
        var position = scroll.content.anchoredPosition;
        position.y = Mathf.Clamp(position.y + adjustment, 0f, Mathf.Max(0f, scroll.content.rect.height - viewport.height));
        scroll.content.anchoredPosition = position;
    }
}
