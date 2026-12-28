using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Display;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// A vertical journal page. Add rows to <see cref="Content"/> and let their preferred
/// heights determine the scroll range.
/// </summary>
internal sealed class ScrollPane {
    private readonly ScrollRect scroll;
    internal RectTransform Root => (RectTransform)scroll.transform;
    internal readonly RectTransform Content;

    // Unity can report zero when the whole page fits. Restoring zero after a hint
    // or result makes the page taller would scroll the first input out of view.
    internal float Position => Content.rect.height <= scroll.viewport.rect.height ? 1 : scroll.verticalNormalizedPosition;

    internal ScrollPane(RectTransform parent, string name, int gap = 10, bool focusScrollbar = false) {
        var pane = Box(parent, name);
        var viewport = Box(pane, "Viewport");
        viewport.Fill(right: 16);
        viewport.Paint(null, Color.white, true);
        viewport.gameObject.AddComponent<Mask>().showMaskGraphic = false;
        Content = Column(viewport, "Content", gap);
        Content.TopRow(0, 0);
        Content.pivot = Top;
        Content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = pane.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = Content;
        scroll.horizontal = scroll.inertia = false;
        scroll.scrollSensitivity = 46;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.verticalScrollbar = CreateScrollbar(pane, focusScrollbar);
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private static Scrollbar CreateScrollbar(RectTransform pane, bool focusScrollbar) {
        var strip = Box(pane, "Scroll bar");
        var bar = strip.gameObject.AddComponent<Scrollbar>();
        strip.anchorMin = Vector2.right;
        strip.anchorMax = Vector2.one;
        strip.offsetMin = new Vector2(-14, 0);
        strip.offsetMax = Vector2.zero;
        strip.Paint(null, Color.clear, true);
        var grip = Box(strip, "Handle");
        grip.Fill();
        var thumb = Box(grip, "Indicator");
        thumb.Fill(5, 0, 5);
        if (!focusScrollbar) bar.navigation = new Navigation { mode = Navigation.Mode.None };
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.targetGraphic = thumb.Paint(null, Color.white);
        var colors = bar.colors;
        colors.normalColor = Gold;
        colors.selectedColor = Jade;
        bar.colors = colors;
        bar.handleRect = grip;
        return bar;
    }

    /// <summary>
    /// Applies a saved scroll position after the visible rows have changed.
    /// A position of one shows the top of the page.
    /// </summary>
    internal void Restore(float position) {
        scroll.StopMovement();
        LayoutRebuilder.ForceRebuildLayoutImmediate(Content);
        scroll.verticalNormalizedPosition = Mathf.Clamp01(position);
    }

    internal static void Reveal(GameObject selected) {
        var pane = selected.GetComponentInParent<ScrollRect>();
        if (!pane || !pane.isActiveAndEnabled || !selected.transform.IsChildOf(pane.content)) return;
        var rect = (RectTransform)selected.transform;
        var top = pane.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.max)).y;
        var bottom = pane.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).y;
        var bounds = pane.viewport.rect;
        float dy = top > bounds.yMax ? bounds.yMax - top : bottom < bounds.yMin ? bounds.yMin - bottom : 0;
        if (dy != 0) pane.content.anchoredPosition += new Vector2(0, dy);
    }
}
