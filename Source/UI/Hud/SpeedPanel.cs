using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Configuration;
using SpeedrunGym.Tools;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

/// <summary>
/// The speed sampler keeps every peak. This readout refreshes ten times a second.
/// </summary>
internal sealed class SpeedPanel {
    private const int Inset = 28;
    private const int Height = 92;
    private const int Width = 272;
    internal const int TopEdge = Inset + Height;

    private readonly RectTransform root;
    private readonly JournalArt art;
    private readonly Image backdrop, marker;
    private readonly Text mode, live, best;
    private SpeedometerPosition? position;
    private float refreshAt;
    private float lastSpeed = -1;
    private float lastTop = -1;

    internal SpeedPanel(RectTransform canvas, JournalArt art) {
        this.art = art;
        root = Box(canvas, "Speed");
        backdrop = root.Backboard();

        mode = art.Text(root, "", 21, Ivory);
        mode.rectTransform.At(Vector2.up, 0, -2, 208, 34);
        mode.Fit(16, 21);
        art.Text(root, "Best", 18, Gold, TextAnchor.MiddleRight).rectTransform.At(Vector2.one, 0, -3, 60, 32);
        live = art.Text(root, "", 38, Ivory, TextAnchor.MiddleRight);
        live.rectTransform.At(Vector2.zero, 0, 0, 100, 50);
        art.Text(root, "u/s", 18, Silver).rectTransform.At(Vector2.zero, 108, 5, 42, 32);
        best = art.Text(root, "", 27, Gold, TextAnchor.MiddleRight);
        best.rectTransform.At(Vector2.right, 0, 0, 105, 46);

        var gauge = Box(root, "Speed relative to best");
        gauge.At(Left, 0, 7, Width, 2);
        gauge.Paint(null, new Color(Gold.r, Gold.g, Gold.b, .56f));
        marker = Box(gauge, "Current speed").Paint(art[Motif.Star], Ivory);
        marker.rectTransform.At(Left, 0, 0, 18, 18);
        root.SetVisible(false);
    }

    internal void Show(SpeedReading sample, Settings settings) {
        if (!sample.Visible) {
            Hide();
            return;
        }

        var now = Time.unscaledTime;
        if (position != settings.SpeedPosition.Value) {
            position = settings.SpeedPosition.Value;
            bool left = position == SpeedometerPosition.BottomLeft;
            root.At(left ? Vector2.zero : Vector2.right, left ? Inset : -Inset, Inset, Width, Height);
            backdrop.sprite = art.Backboard;
            mode.font = art.Heading;
            root.SetVisible(true);
        } else if (now < refreshAt) return;

        refreshAt = now + .1f;
        mode.text = settings.SpeedMode.Value == SpeedMeasurement.Horizontal ? "Horizontal speed" : "Total speed";
        Number(live, sample.Current, ref lastSpeed);
        Number(best, sample.Top, ref lastTop);
        float fraction = sample.Top > 0 ? Mathf.Clamp01(sample.Current / sample.Top) : 0;
        marker.rectTransform.anchoredPosition = new Vector2(fraction * Width - 9, 0);
    }

    internal void Hide() {
        if (!position.HasValue) return;
        position = null;
        root.SetVisible(false);
    }

    private static void Number(Text label, float value, ref float previous) {
        float rounded = Mathf.Round(value * 10) / 10;
        if (rounded == previous) return;
        previous = rounded;
        label.text = rounded.ToString(rounded < 1000 ? "0.0" : "0.##E+0", CultureInfo.InvariantCulture);
    }
}
