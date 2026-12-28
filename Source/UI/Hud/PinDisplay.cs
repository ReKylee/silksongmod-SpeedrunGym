using System;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Display;

/// <summary>
/// Shows the selected sequence and the progress the recognizer has already reported.
/// </summary>
internal sealed class PinDisplay : IDisposable {
    private readonly Settings settings;
    private readonly JournalArt art;
    private readonly RectTransform root;
    private readonly UnityEngine.UI.Text caption;
    private readonly UnityEngine.UI.Image frame;
    private readonly PromptStrip strip;
    private readonly PromptDevice device = new();
    private Selection? current;
    private Layout layout;

    private readonly record struct Layout(StripPosition Position, bool AboveSpeed, float Opacity);

    internal PinDisplay(RectTransform canvas, JournalArt art, Settings settings) {
        this.art = art;
        this.settings = settings;
        root = Column(canvas, "Pinned inputs", 4, 10);
        frame = root.Frame(art[Motif.Readout]);
        var fit = root.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        fit.verticalFit = fit.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        caption = art.Text(root, "", 20, Gold, TextAnchor.MiddleCenter);
        caption.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        strip = new PromptStrip(root, art, true);
        root.SetVisible(false);
    }

    internal void Update(HeroController? hero, int done, float direction, bool speedVisible) {
        if (settings.Pinned is not { } pin || !CanDisplay(hero, pin.Technique)) {
            Hide();
            return;
        }

        if (device.Changed() || current != pin) {
            if (current == null) art.Refresh();
            caption.font = art.Heading;
            caption.text = ResultText.Title(pin.Technique.ShortName, pin.Sequence);
            strip.Bind(pin.Sequence);
        }

        var position = settings.PinPosition.Value;
        bool overlaps = speedVisible && (position switch {
            StripPosition.BottomLeft => settings.SpeedPosition.Value == SpeedometerPosition.BottomLeft,
            StripPosition.BottomRight => settings.SpeedPosition.Value == SpeedometerPosition.BottomRight,
            _ => false
        });
        var next = new Layout(position, overlaps, settings.BackgroundOpacity.Value);
        if (current == null || layout != next) Place(next);
        current = pin;
        strip.Highlight(done, direction);
    }

    private static bool CanDisplay(HeroController? hero, Technique owner) {
        if (Runtime.Playable(hero)) return true;
        // These moves span a doorway, including the frames when the game takes control.
        if (!hero || !hero!.isActiveAndEnabled ||
            hero.cState is not { transitioning: true, dead: false, isPaused: false }) return false;
        return owner.CrossesRooms;
    }

    private void Place(Layout next) {
        layout = next;
        var bottom = next.AboveSpeed ? SpeedPanel.TopEdge + 12 : 24;
        var (anchor, offset) = next.Position switch {
            StripPosition.BottomCenter => (Bottom, new Vector2(0, 20)),
            StripPosition.BottomLeft => (Vector2.zero, new Vector2(28, bottom)),
            StripPosition.BottomRight => (Vector2.right, new Vector2(-28, bottom)),
            _ => (Top, new Vector2(0, -20))
        };
        root.anchorMin = root.anchorMax = root.pivot = anchor;
        root.anchoredPosition = offset;
        frame.enabled = next.Opacity > 0;
        frame.color = new Color(1, 1, 1, next.Opacity * .01f);
        root.SetVisible(true);
    }

    internal void Hide() {
        if (current == null) return;
        current = null;
        device.Dispose();
        root.SetVisible(false);
    }

    public void Dispose() => device.Dispose();
}
