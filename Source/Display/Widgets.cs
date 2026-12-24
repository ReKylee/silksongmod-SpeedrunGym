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

    internal static RectTransform Layer(string name, int order, bool interactive = false) {
        var root = Box(null, name);
        var canvas = root.gameObject.AddComponent<Canvas>();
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

    internal static void SetVisible(this Component component, bool visible) {
        if (component.gameObject.activeSelf != visible) component.gameObject.SetActive(visible);
    }

    internal static void Fill(this RectTransform rect, float left = 0, float top = 0, float right = 0, float bottom = 0) {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }

    internal static void At(this RectTransform rect, Vector2 anchor, float x, float y, float width, float height) {
        rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    internal static void TopRow(this RectTransform rect, float top, float height, float inset = 0) {
        rect.anchorMin = Vector2.up;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, -top - height);
        rect.offsetMax = new Vector2(-inset, -top);
    }

    internal static LayoutElement Size(this Component view, float width = -1, float height = -1, float grow = 0) {
        var size = view.gameObject.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = height;
        size.minWidth = size.preferredWidth = width;
        size.flexibleWidth = grow;
        return size;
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

    internal static Image Paint(this RectTransform rect, Sprite? sprite, Color color, bool interactive = false) {
        var image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = interactive;
        image.preserveAspect = sprite;
        return image;
    }

    internal static Image Frame(this RectTransform rect, Sprite sprite, bool interactive = false, float opacity = 1) {
        var image = rect.Paint(sprite, new Color(1, 1, 1, opacity), interactive);
        image.type = Image.Type.Sliced;
        image.preserveAspect = false;
        return image;
    }

    internal static Text Label(this RectTransform rect, Font font, string value, int size, Color color,
        TextAnchor anchor = TextAnchor.MiddleLeft) {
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
