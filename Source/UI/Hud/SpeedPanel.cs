using System.Globalization;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Tools;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

/// <summary>
/// The speed sampler keeps every peak. This readout refreshes ten times a second.
/// </summary>
internal sealed class SpeedPanel {
    private const int Inset = 28;
    private const int Height = 76;
    internal const int TopEdge = Inset + Height;

    private readonly RectTransform root;
    private readonly UnityEngine.UI.Text mode, live, best;
    private SpeedometerPosition? position;
    private float refreshAt;
    private float lastSpeed = -1;
    private float lastTop = -1;

    internal SpeedPanel(RectTransform canvas, JournalArt art) {
        root = Box(canvas, "Speed");
        root.Frame(art[Motif.Readout], opacity: .88f);
        mode = art.Text(root, "", 15, Silver);
        mode.rectTransform.At(Vector2.up, 16, -8, 134, 22);
        art.Text(root, "Top", 15, Gold, TextAnchor.MiddleRight).rectTransform.At(Vector2.one, -16, -8, 70, 22);
        live = art.Text(root, "", 28, Ivory, TextAnchor.MiddleRight);
        live.rectTransform.At(Vector2.zero, 12, 10, 87, 38);
        art.Text(root, "u/s", 15, Silver).rectTransform.At(Vector2.zero, 104, 13, 32, 24);
        best = art.Text(root, "", 22, Gold, TextAnchor.MiddleRight);
        best.rectTransform.At(Vector2.right, -16, 10, 76, 34);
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
            root.At(left ? Vector2.zero : Vector2.right, left ? Inset : -Inset, Inset, 232, Height);
            root.SetVisible(true);
        } else if (now < refreshAt) return;

        refreshAt = now + .1f;
        mode.text = settings.SpeedMode.Value == SpeedMeasurement.Horizontal ? "Horizontal speed" : "Total speed";
        Number(live, sample.Current, ref lastSpeed);
        Number(best, sample.Top, ref lastTop);
    }

    internal void Hide() {
        if (!position.HasValue) return;
        position = null;
        root.SetVisible(false);
    }

    private static void Number(UnityEngine.UI.Text label, float value, ref float previous) {
        float rounded = Mathf.Round(value * 10) / 10;
        if (rounded == previous) return;
        previous = rounded;
        label.text = rounded.ToString(rounded < 1000 ? "0.0" : "0.##E+0", CultureInfo.InvariantCulture);
    }
}
