using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.WorldToasts;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedrunGym.Source.Menu;

internal sealed partial class PracticeMenu {
    internal RectTransform AddGroup(RectTransform parent, string title, string description = "") {
        var group = CreateRect(title, parent);
        JournalArt.Frame(AddImage(group, Color.white, false), art.Panel);
        var layout = group.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 18, 18);
        layout.spacing = 12f;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var heading = CreateText("Heading", group, title, 24, MenuPalette.Accent);
        heading.alignment = TextAnchor.MiddleCenter;
        if (!string.IsNullOrWhiteSpace(description)) {
            var hint = CreateText("Description", group, description, 18, MenuPalette.Muted);
            hint.alignment = TextAnchor.MiddleCenter;
        }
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

    internal void AddCardPreview(RectTransform parent, ConfigEntry<ToastPlacement> position) {
        var row = CreateActionRow(parent);
        row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        var caption = CreateText("Preview label", row, "Preview", 17, MenuPalette.Muted);
        caption.alignment = TextAnchor.MiddleRight;
        var example = new ResultCard(CreateRect("Preview", row), font, art);
        var size = example.Rect.gameObject.AddComponent<LayoutElement>();

        void Refresh() {
            string? detail = CoachFeedback.ShowTiming.Value
                ? CoachFeedback.FormatDelay("Dash", new CoachInterval(3, 50)) : null;
            var bounds = example.ShowFeedback(position.Value, TechniqueCatalog.Get("pogo-dash").Name,
                CoachVerdict.Almost, "Repress Sprint sooner.", detail, "Dash sooner");
            size.preferredWidth = bounds.x;
            size.preferredHeight = bounds.y;
        }
        Bind(position, _ => Refresh());
        Bind(CoachFeedback.ShowTiming, _ => Refresh());
        Bind(CoachFeedback.ShowFrames, _ => Refresh());
    }

    internal void AddToggle(RectTransform parent, string title, string description, ConfigEntry<bool> entry) {
        var row = CreateRow(parent, title, description, out var host);
        var toggleRect = CreateRect(title, host);
        toggleRect.anchorMin = Vector2.right;
        toggleRect.anchorMax = Vector2.one;
        toggleRect.offsetMin = new Vector2(-108, 2);
        toggleRect.offsetMax = new Vector2(0, -2);
        var background = JournalArt.Frame(AddImage(toggleRect, Color.white, true), art.Button);
        var indicator = Icon(toggleRect, "Enabled", art.Checked, 26, 22);
        var label = CreateText("Value", toggleRect, "", 20, MenuPalette.Text);
        Stretch(label.rectTransform, 34f, 0f, 10f, 0f);
        label.alignment = TextAnchor.MiddleCenter;
        var toggle = toggleRect.gameObject.AddComponent<Toggle>();
        toggle.targetGraphic = background;
        toggle.colors = ButtonColors();
        RegisterControl(toggle, row);
        toggle.onValueChanged.AddListener(value => {
            CancelCapture();
            entry.Value = value;
        });
        Bind(entry, value => {
            toggle.SetIsOnWithoutNotify(value);
            indicator.sprite = value ? art.Checked : art.Empty;
            indicator.color = value ? MenuPalette.Good : MenuPalette.Muted;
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
                Stretch(label.rectTransform, 20, 10, 20, 10);
                label.resizeTextMinSize = 12;
                label.resizeTextMaxSize = 17;
                var mark = CreateSelectionMark(label, 34, 10);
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
        var dropdown = PracticeDropdown.Create(host, font, art);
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
        var row = CreateRow(parent, title, description, out var host);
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
            clear = CreateIconButton(host, "Clear shortcut", art.Close);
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
            var channelRow = CreateRow(parent, names[channel], "", out var sliderHost);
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

    internal Button AddButton(RectTransform parent, string title, Action action, bool closeOnClick = false,
        Sprite? icon = null) {
        var button = CreateButton(parent, title, out var label);
        var rect = (RectTransform)button.transform;
        if (icon) {
            var content = CreateActionRow(rect);
            Stretch(content, 10, 0, 10);
            var row = content.GetComponent<HorizontalLayoutGroup>();
            row.childForceExpandWidth = false;
            row.spacing = 8;
            var image = Icon(content, title, icon!, 24);
            var iconSize = image.gameObject.AddComponent<LayoutElement>();
            iconSize.minWidth = iconSize.preferredWidth = iconSize.preferredHeight = 24;
            label.rectTransform.SetParent(content, false);
            label.gameObject.AddComponent<LayoutElement>().preferredHeight = 26;
        }
        var size = button.gameObject.AddComponent<LayoutElement>();
        size.preferredHeight = 48;
        if (icon) size.preferredWidth = 168;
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
        var label = CreateLabelGroup(row, title, description);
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

    private RectTransform CreateLabelGroup(RectTransform parent, string title, string description) {
        var group = CreateRect(title, parent);
        var layout = group.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        CreateText("Label", group, title, 20, MenuPalette.Text);
        if (!string.IsNullOrWhiteSpace(description)) CreateText("Description", group, description, 18, MenuPalette.Muted);
        return group;
    }

    private Slider CreateSlider(RectTransform parent, float min, float max, out Text label) {
        label = CreateText("Value", parent, "", 18, MenuPalette.Accent);
        label.alignment = TextAnchor.MiddleRight;
        label.rectTransform.anchorMin = Vector2.right;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(-76, 0);
        label.rectTransform.offsetMax = Vector2.zero;
        var rect = CreateRect("Slider", parent);
        Stretch(rect, 0, 4, 82, 4);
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
        handle.sizeDelta = new Vector2(30, 0);
        var handleImage = AddImage(handle, Color.white, true);
        art.StyleHandle(handleImage);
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
        var button = CreateButtonBase(rect);
        label = CreateText("Label", rect, title, 20, MenuPalette.Text);
        Stretch(label.rectTransform, 12, 0, 12);
        label.alignment = TextAnchor.MiddleCenter;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 14;
        label.resizeTextMaxSize = 20;
        return button;
    }

    private Button CreateMenuItem(RectTransform parent, string title, out Text label) {
        var button = CreateButton(parent, title, out label);
        button.image.color = Color.clear;
        button.targetGraphic = label;
        label.color = Color.white;
        button.colors = ButtonColors(MenuPalette.Muted);
        return button;
    }

    private Button CreateButtonBase(RectTransform rect) {
        var image = JournalArt.Frame(AddImage(rect, Color.white, true), art.Button);
        var button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.colors = ButtonColors();
        return button;
    }

    private Button CreateIconButton(RectTransform parent, string name, Sprite sprite) {
        var rect = CreateRect(name, parent);
        var button = CreateButtonBase(rect);
        Icon(rect, "Icon", sprite, 30);
        return button;
    }

    private static Image Icon(RectTransform parent, string name, Sprite sprite, float size, float? left = null) {
        var rect = CreateRect(name, parent);
        rect.anchorMin = rect.anchorMax = new Vector2(left.HasValue ? 0 : .5f, .5f);
        rect.sizeDelta = new Vector2(size, size);
        rect.anchoredPosition = new Vector2(left ?? 0, 0);
        var image = AddImage(rect, MenuPalette.Text, false);
        image.sprite = sprite;
        image.preserveAspect = true;
        return image;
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
        if (size >= 22) headings.Add(text);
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

    private GameObject CreateSelectionMark(Text label, float size = 50, float gap = 15) {
        var mark = CreateRect("Selected", label.rectTransform);
        Stretch(mark);
        var left = Icon(mark, "Left cursor", art.Star, size, -gap);
        var right = Icon(mark, "Right cursor", art.Star, size);
        right.rectTransform.anchorMin = right.rectTransform.anchorMax = new Vector2(1, .5f);
        right.rectTransform.anchoredPosition = new Vector2(gap, 0);
        right.rectTransform.localScale = new Vector3(-1, 1, 1);
        art.StyleCursor(left, size);
        art.StyleCursor(right, size);
        mark.gameObject.SetActive(false);
        return mark.gameObject;
    }

    internal static ColorBlock ButtonColors(Color? normal = null) => new() {
        normalColor = normal ?? new Color(.83f, .86f, .94f, .90f),
        highlightedColor = Color.white,
        pressedColor = new Color(.84f, .72f, .60f),
        selectedColor = new Color(1, .93f, .82f),
        disabledColor = new Color(.7f, .7f, .7f, .45f),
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
