using UnityEngine;
using Image = UnityEngine.UI.Image;
using Text = UnityEngine.UI.Text;
using SpeedrunGym.Movement;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

/// <summary>
/// Projects the jump ruler onto the HUD. All marker heights share the same takeoff point.
/// </summary>
internal sealed class RulerView {
    private static readonly Color Mint = new(.58f, 1, .82f);
    private static readonly Color Lilac = new(.81f, .69f, 1);
    private static readonly Color Blue = new(.54f, .84f, 1);
    private static readonly string[] Percentages = MakePercentages();

    private readonly RectTransform origin;
    private readonly RectTransform axis, meter, floor, feet, head, band, target;
    private readonly Text readout, comparison;
    private readonly Image marker, prior;
    private float unit;
    private bool right;
    private Rect viewport;
    private bool pinned;
    private RulerSnapshot drawn;
    private float lastFoot, lastTop;
    private bool drewHead;

    internal RulerView(RectTransform canvas, JournalArt art) {
        origin = Box(canvas, "Height ruler");
        origin.sizeDelta = Vector2.zero;
        axis = Line(origin, "Guide", 3, 1, new Color(.95f, .95f, 1, .62f)).rectTransform;
        meter = Line(origin, "Rise", 6, 1, Mint).rectTransform;
        axis.pivot = meter.pivot = Bottom;
        floor = Line(origin, "Takeoff", 46, 3, Silver).rectTransform;
        band = Line(origin, "Target range", 76, 1, new Color(.58f, 1, .82f, .34f)).rectTransform;
        target = Line(origin, "Target", 76, 4, Mint).rectTransform;
        prior = Line(origin, "Comparison", 58, 4, Gold);
        marker = Line(origin, "Height", 60, 4, Color.white);
        head = Box(origin, "Head");
        head.sizeDelta = Vector2.zero;
        Line(head, "Left", 16, 4, Lilac).rectTransform.anchoredPosition = Vector2.left * 14;
        Line(head, "Right", 16, 4, Lilac).rectTransform.anchoredPosition = Vector2.right * 14;
        feet = Line(origin, "Feet", 50, 6, Color.white).rectTransform;
        readout = Caption();
        comparison = Caption();
        Hide();

        Text Caption() {
            var label = art.Text(origin, "", 20, Color.white, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            label.rectTransform.sizeDelta = new Vector2(96, 30);
            Outline(label.rectTransform);
            return label;
        }
    }

    private static string[] MakePercentages() {
        var labels = new string[101];
        for (int i = 0; i < labels.Length; i++) labels[i] = $"{i}%";
        return labels;
    }

    private static Image Line(RectTransform parent, string name, float width, float height, Color ink) {
        var rect = Box(parent, name);
        rect.sizeDelta = new Vector2(width, height);
        var line = rect.Paint(null, ink);
        Outline(rect);
        return line;
    }

    private static void Outline(RectTransform rect) {
        var outline = rect.gameObject.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor = new Color(.02f, .03f, .06f, .9f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    internal void Hide() {
        unit = 0;
        pinned = false;
        drawn = default;
        origin.SetVisible(false);
    }

    /// <summary>
    /// Call after the camera moves. The ruler owns one set of labels and strokes for its lifetime.
    /// Only the feet, head and live wall meter need to follow each frame of the ascent.
    /// </summary>
    internal void Draw(in Projection view, HeroController? hero, in RulerSnapshot jump, bool showHead) {
        if (!jump.Visible || !hero || !hero!.isActiveAndEnabled || !hero.Body) {
            Hide();
            return;
        }

        // Bounds come from the last simulation tick. Carry their offset to the rendered pose.
        var body = hero.Bounds;
        var pose = ((Component)hero).transform.position;
        float footY = pose.y + (body.min.y - hero.Body.position.y);
        float baseY = jump.Takeoff ?? footY;
        float lastUnit = unit;
        bool wasRight = right;
        if (body.size.y <= 0 || !Place(view, pose, baseY, jump)) {
            Hide();
            return;
        }

        bool changed = jump != drawn || showHead != drewHead || right != wasRight || lastUnit != unit;
        if (changed) {
            origin.SetVisible(true);
            head.SetVisible(showHead);
            floor.SetVisible(jump.Takeoff.HasValue);
            axis.SetVisible(showHead || jump.Takeoff.HasValue);
            ShowMarks(jump);
            drawn = jump;
            drewHead = showHead;
        }
        float foot = (footY - baseY) * unit;
        float top = foot + (showHead ? unit * body.size.y : 0);
        if (!changed && lastFoot == foot && lastTop == top) return;
        lastFoot = foot;
        lastTop = top;
        feet.anchoredPosition = new Vector2(0, foot);
        if (showHead) head.anchoredPosition = new Vector2(0, top);
        float comparisonHeight = jump.Cloak ?? jump.Previous ?? 0;
        float highest = Mathf.Max(jump.Target?.Maximum ?? 0, Mathf.Max(jump.Peak ?? 0, comparisonHeight));
        float lowest = Mathf.Min(Mathf.Min(0, foot), comparisonHeight * unit);
        if (axis.anchoredPosition.y != lowest) axis.anchoredPosition = new Vector2(0, lowest);
        float height = Mathf.Max(highest * unit, top) - lowest + 12;
        if (axis.sizeDelta.y != height) axis.sizeDelta = new Vector2(3, height);
        if (changed || jump.ShowMeter && !jump.Peak.HasValue) ShowRise(jump, foot);
    }

    private bool Place(in Projection view, Vector3 pose, float baseY, in RulerSnapshot jump) {
        bool sameLaunch = jump.Takeoff == drawn.Takeoff && jump.Right == drawn.Right;
        if (pinned && jump.Pinned && sameLaunch && viewport == view.Bounds) return true;
        if (!view.Locate(pose, out var at) || !view.Locate(pose + Vector3.up, out var above)) return false;
        float scale = above.y - at.y;
        if (!(scale > 0) || !float.IsFinite(scale)) return false;
        if (unit <= 0 || !jump.Takeoff.HasValue || !sameLaunch) right = jump.Right;
        pinned = jump.Pinned;
        viewport = view.Bounds;
        // A pair of screen projections can differ by a fraction of a pixel as the camera pans.
        if (Mathf.Abs(unit - scale) > .001f || unit <= 0) unit = scale;
        float reach = Mathf.Max(150, 126 + .75f * unit);
        float space = right ? viewport.xMax - at.x : at.x - viewport.xMin;
        if (space < reach + 136 && space < viewport.width / 2) right = !right;
        var position = new Vector2(at.x + (right ? reach : -reach), at.y + unit * (baseY - pose.y));
        if (origin.anchoredPosition != position) origin.anchoredPosition = position;
        return true;
    }

    private void ShowMarks(in RulerSnapshot jump) {
        var goal = jump.Target;
        float full = goal?.Center ?? 0;
        target.SetVisible(goal.HasValue);
        target.anchoredPosition = Vector2.up * (full * unit);
        if (goal is { Tolerance: > 0 } range) {
            // A wide pogo margin can reach the floor, clipping only the lower edge.
            band.SetVisible(true);
            band.sizeDelta = new Vector2(76, (range.Maximum - range.Minimum) * unit);
            band.anchoredPosition = Vector2.up * ((range.Minimum + range.Maximum) * .5f * unit);
        } else band.SetVisible(false);

        meter.SetVisible(jump.ShowMeter);
        marker.enabled = jump.Peak.HasValue;
        readout.enabled = jump.Peak.HasValue || jump.ShowMeter;
        if (jump.Peak is { } peak) marker.rectTransform.anchoredPosition = Vector2.up * (peak * unit);
        float? compare = jump.Cloak ?? jump.Previous;
        prior.enabled = comparison.enabled = compare.HasValue;
        if (compare is not { } height) return;
        prior.rectTransform.anchoredPosition = new Vector2(0, height * unit);
        comparison.color = prior.color = jump.Cloak.HasValue ? Blue : Gold;
        comparison.text = jump.Cloak.HasValue ? "Cloak" : jump.ShowMeter && full > 0 ? Percent(height, full) : "Last";
    }

    private void ShowRise(in RulerSnapshot jump, float foot) {
        float side = right ? 76 : -76;
        float rise = jump.Peak.HasValue ? jump.Peak.Value * unit : Mathf.Max(0, foot);
        if (jump.ShowMeter) meter.sizeDelta = new Vector2(6, rise);
        if (readout.enabled) {
            readout.rectTransform.anchoredPosition = new Vector2(side, rise);
            ShowReading(jump, rise, jump.Target?.Center ?? 0);
        }
        if (!comparison.enabled) return;
        float y = prior.rectTransform.anchoredPosition.y;
        float x = readout.enabled && Mathf.Abs(y - rise) < 28 ? -side : side;
        if (comparison.rectTransform.anchoredPosition != new Vector2(x, y))
            comparison.rectTransform.anchoredPosition = new Vector2(x, y);
    }

    private void ShowReading(in RulerSnapshot jump, float rise, float full) {
        string note = jump.Pogo ? "Pogo" : "Peak";
        Color ink = Color.white;
        if (jump.ShowMeter && full > 0) note = Percent(rise, full * unit);
        // The walljump reference line never grades height.
        else if (jump.Peak is { } peak && jump.Target is { } range && (jump.Pogo || range != HeightReference.Wall)) {
            bool below = peak < range.Minimum, above = peak > range.Maximum;
            note = below ? "Higher" : above ? "Lower" : "In band";
            ink = below || above ? Gold : Mint;
        }
        if (readout.text != note) readout.text = note;
        if (readout.color != ink) readout.color = marker.color = ink;
    }

    private static string Percent(float value, float full) =>
        Percentages[Mathf.Clamp(Mathf.RoundToInt(100 * value / full), 0, 100)];
}
