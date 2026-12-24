using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Movement;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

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
    private bool inFlight;
    private Rect viewport;
    private bool pinned;

    internal RulerView(RectTransform canvas, JournalArt art) {
        origin = Box(canvas, "Height ruler");
        origin.sizeDelta = Vector2.zero;
        axis = Line(origin, "Guide", 3, 1, new Color(.95f, .95f, 1, .62f));
        meter = Line(origin, "Rise", 6, 1, Mint);
        axis.pivot = meter.pivot = Bottom;
        floor = Line(origin, "Takeoff", 46, 3, Silver);
        band = Line(origin, "Target range", 76, 1, new Color(.58f, 1, .82f, .34f));
        target = Line(origin, "Target", 76, 4, Mint);
        prior = Line(origin, "Comparison", 58, 4, Gold).GetComponent<Image>();
        marker = Line(origin, "Height", 60, 4, Color.white).GetComponent<Image>();
        head = Box(origin, "Head");
        head.sizeDelta = Vector2.zero;
        Line(head, "Left", 16, 4, Lilac).anchoredPosition = Vector2.left * 14;
        Line(head, "Right", 16, 4, Lilac).anchoredPosition = Vector2.right * 14;
        feet = Line(origin, "Feet", 50, 6, Color.white);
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

    private static RectTransform Line(RectTransform parent, string name, float width, float height, Color ink) {
        var rect = Box(parent, name);
        rect.sizeDelta = new Vector2(width, height);
        rect.Paint(null, ink);
        Outline(rect);
        return rect;
    }

    private static void Outline(RectTransform rect) {
        var outline = rect.gameObject.AddComponent<UnityEngine.UI.Outline>();
        outline.effectColor = new Color(.02f, .03f, .06f, .9f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);
    }

    internal void Hide() {
        inFlight = false;
        pinned = false;
        origin.SetVisible(false);
    }

    internal void Draw(in Projection view, HeroController? hero, in RulerSnapshot jump, bool showHead) {
        if (!hero || !hero!.isActiveAndEnabled || !hero.col2d || !hero.col2d.enabled || !hero.rb2d) {
            origin.SetVisible(false);
            return;
        }

        // Bounds come from the last simulation tick. Carry their offset to the rendered pose.
        var body = hero.col2d.bounds;
        var pose = hero.transform.position;
        float footY = pose.y + (body.min.y - hero.rb2d.position.y);
        float baseY = jump.Takeoff ?? footY;
        if (!Place(view, pose, baseY, jump)) {
            origin.SetVisible(false);
            return;
        }

        origin.SetVisible(true);
        float foot = (footY - baseY) * unit;
        float top = foot + (showHead ? unit * body.size.y : 0);
        feet.anchoredPosition = new Vector2(0, foot);
        head.SetVisible(showHead);
        head.anchoredPosition = new Vector2(0, top);
        floor.SetVisible(jump.Takeoff.HasValue);
        axis.SetVisible(showHead || jump.Takeoff.HasValue);
        float highest = Mathf.Max((float)(jump.Target?.Maximum ?? 0), Mathf.Max(jump.Peak ?? 0, jump.Previous ?? 0));
        float lowest = Mathf.Min(0, foot);
        axis.anchoredPosition = new Vector2(0, lowest);
        axis.sizeDelta = new Vector2(3, Mathf.Max(highest * unit, top) - lowest + 12);
        ShowMarks(jump, foot);
    }

    private bool Place(in Projection view, Vector3 pose, float baseY, in RulerSnapshot jump) {
        if (pinned && jump.Pinned && viewport == view.Bounds) return true;
        if (!view.Locate(pose, out var at) || !view.Locate(pose + Vector3.up, out var above)) return false;
        float scale = above.y - at.y;
        if (!(scale > 0) || !float.IsFinite(scale)) return false;
        if (!inFlight || !jump.Takeoff.HasValue) right = jump.Right;
        inFlight = jump.Takeoff.HasValue;
        pinned = jump.Pinned;
        viewport = view.Bounds;
        unit = scale;
        float reach = Mathf.Max(150, 126 + .75f * unit);
        float space = right ? viewport.xMax - at.x : at.x - viewport.xMin;
        if (space < reach + 136 && space < viewport.width / 2) right = !right;
        origin.anchoredPosition = new Vector2(at.x + (right ? reach : -reach), at.y + unit * (baseY - pose.y));
        return true;
    }

    private void ShowMarks(in RulerSnapshot jump, float foot) {
        var goal = jump.Target;
        float full = (float)(goal?.Center ?? 0);
        target.SetVisible(goal.HasValue);
        target.anchoredPosition = Vector2.up * (full * unit);
        float span = goal.HasValue ? unit * (float)(goal.Value.Maximum - goal.Value.Minimum) : 0;
        band.SetVisible(span > 0);
        band.sizeDelta = new Vector2(76, span);
        band.anchoredPosition = target.anchoredPosition;

        float side = right ? 76 : -76;
        float rise = jump.Peak.HasValue ? jump.Peak.Value * unit : Mathf.Max(0, foot);
        meter.SetVisible(jump.ShowMeter);
        meter.sizeDelta = new Vector2(6, rise);
        marker.enabled = jump.Peak.HasValue;
        marker.rectTransform.anchoredPosition = Vector2.up * rise;
        readout.enabled = jump.Peak.HasValue || jump.ShowMeter;
        readout.rectTransform.anchoredPosition = new Vector2(side, rise);
        string note = jump.Pogo ? "Pogo" : "Peak";
        Color ink = Color.white;
        if (jump.ShowMeter && full > 0) note = Percent(rise, full * unit);
        else if (jump.Peak is { } peak && goal is { } range) {
            bool below = peak < range.Minimum, above = peak > range.Maximum;
            note = below ? "Higher" : above ? "Lower" : "In band";
            ink = below || above ? Gold : Mint;
        }
        readout.text = note;
        readout.color = marker.color = ink;

        float? compare = jump.Cloak ?? jump.Previous;
        prior.enabled = comparison.enabled = compare.HasValue;
        if (compare is not { } height) return;
        float y = height * unit;
        prior.rectTransform.anchoredPosition = new Vector2(0, y);
        comparison.rectTransform.anchoredPosition = new Vector2(readout.enabled && Mathf.Abs(y - rise) < 28 ? -side : side, y);
        comparison.color = prior.color = jump.Cloak.HasValue ? Blue : Gold;
        comparison.text = jump.Cloak.HasValue ? "Cloak" : jump.ShowMeter && full > 0 ? Percent(height, full) : "Last";
    }

    private static string Percent(float value, float full) =>
        Percentages[Mathf.Clamp(Mathf.RoundToInt(100 * value / full), 0, 100)];
}
