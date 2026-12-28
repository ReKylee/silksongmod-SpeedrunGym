using UnityEngine;
using UnityEngine.UI;

namespace SpeedrunGym.Display;

internal static class Widgets {
    internal static readonly Color Ivory = new(.95f, .93f, .88f);
    internal static readonly Color Silver = new(.71f, .73f, .73f);
    internal static readonly Color Gold = new(.91f, .79f, .61f);
    internal static readonly Color Jade = new(.55f, .81f, .70f);
    internal static readonly Color Amber = new(.90f, .73f, .46f);
    internal static readonly Color Coral = new(.90f, .55f, .52f);
    internal static readonly Color Sky = new(.62f, .75f, .86f);
    internal static readonly Vector2 Center = new(.5f, .5f);
    internal static readonly Vector2 Top = new(.5f, 1f);
    internal static readonly Vector2 Bottom = new(.5f, 0f);
    internal static readonly Vector2 Left = new(0f, .5f);
    internal static readonly Vector2 Right = new(1f, .5f);

    internal static RectTransform Box(Transform? parent, string name) {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        if (parent) rect.SetParent(parent, false);
        return rect;
    }

    /// <summary>
    /// Creates an overlay that survives scene changes. Its owner destroys the root
    /// when the plugin unloads. Only interactive layers accept pointer events.
    /// </summary>
    internal static RectTransform Layer(string name, int order, bool interactive = false) {
        var root = Box(null, name);
        var canvas = root.gameObject.AddComponent<Canvas>();
        canvas.pixelPerfect = true;
        canvas.sortingOrder = order;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scale = root.gameObject.AddComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1920, 1080);
        scale.matchWidthOrHeight = 1;
        if (interactive) root.gameObject.AddComponent<GraphicRaycaster>();
        Object.DontDestroyOnLoad(root.gameObject);
        return root;
    }

    internal static RectTransform Column(RectTransform parent, string name, int spacing = 8, int padding = 0) {
        var root = Box(parent, name);
        var column = root.gameObject.AddComponent<VerticalLayoutGroup>();
        SetLayout(column, spacing, padding);
        column.childForceExpandWidth = true;
        return root;
    }

    internal static RectTransform Row(RectTransform parent, string name, int spacing = 8, int padding = 0,
        TextAnchor alignment = TextAnchor.MiddleCenter) {
        var root = Box(parent, name);
        var row = root.gameObject.AddComponent<HorizontalLayoutGroup>();
        SetLayout(row, spacing, padding);
        row.childAlignment = alignment;
        return root;
    }

    private static void SetLayout(HorizontalOrVerticalLayoutGroup group, int spacing, int padding) {
        group.padding = new RectOffset(padding, padding, padding, padding);
        group.spacing = spacing;
        group.childControlHeight = group.childControlWidth = true;
        group.childForceExpandHeight = group.childForceExpandWidth = false;
    }

    extension(Component view) {
        internal void SetVisible(bool visible) {
            if (view.gameObject.activeSelf != visible) view.gameObject.SetActive(visible);
        }

        /// <summary>
        /// Reserves space in a row or column. A size of -1 lets the content set that dimension.
        /// </summary>
        internal LayoutElement Size(float width = -1, float height = -1, float grow = 0) {
            var size = view.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = height;
            size.minWidth = size.preferredWidth = width;
            size.flexibleWidth = grow;
            return size;
        }
    }

    extension(RectTransform rect) {
        internal void Fill(float left = 0, float top = 0, float right = 0, float bottom = 0) {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>
        /// Places a fixed-size rectangle with its pivot at <paramref name="anchor"/>.
        /// Positive offsets move right and up.
        /// </summary>
        internal void At(Vector2 anchor, float x, float y, float width, float height) {
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        internal void TopRow(float top, float height, float inset = 0) {
            rect.anchorMin = Vector2.up;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, -top - height);
            rect.offsetMax = new Vector2(-inset, -top);
        }

        /// <summary>
        /// Adds a background. Add the <see cref="Selectable"/> first so a disabled
        /// control lets pointer events through.
        /// </summary>
        internal Image Paint(Sprite? sprite, Color color, bool interactive = false) {
            Image image;
            if (interactive && rect.TryGetComponent<Selectable>(out var owner)) {
                var face = rect.gameObject.AddComponent<ControlImage>();
                face.Owner = owner;
                image = face;
            } else {
                image = rect.gameObject.AddComponent<Image>();
            }
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = interactive;
            image.preserveAspect = sprite;
            return image;
        }

        /// <summary>
        /// The game's journal backboard fades at the edges. Keep the text in its dark center.
        /// </summary>
        internal Image Backboard(float opacity = .8f) {
            var shade = Box(rect, "Shadow");
            shade.anchorMin = new Vector2(-.2f, 0);
            shade.anchorMax = new Vector2(1.2f, 1);
            shade.offsetMin = new Vector2(0, -32);
            shade.offsetMax = new Vector2(0, 32);
            return shade.Paint(null, new Color(0, 0, 0, opacity));
        }

        internal Image Frame(Sprite sprite, bool interactive = false, float opacity = 1) {
            var image = rect.Paint(sprite, new Color(1, 1, 1, opacity), interactive);
            image.type = Image.Type.Sliced;
            image.preserveAspect = false;
            return image;
        }

        internal Text Label(Font font, string value, int size, Color color, TextAnchor anchor = TextAnchor.MiddleLeft) {
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.text = value;
            text.fontSize = size;
            text.alignment = anchor;
            text.color = color;
            text.raycastTarget = text.supportRichText = false;
            return text;
        }
    }

    extension(Text label) {
        internal void Fit(int minimum, int maximum) {
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = minimum;
            label.resizeTextMaxSize = maximum;
        }
    }
}

internal sealed class ControlImage : Image {
    internal Selectable Owner = null!;

    public override bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
        Owner && Owner.isActiveAndEnabled && Owner.IsInteractable() && base.IsRaycastLocationValid(screenPoint, eventCamera);
}
