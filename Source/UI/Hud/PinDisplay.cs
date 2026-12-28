using System;
using UnityEngine;
using UnityEngine.UI;
using SpeedrunGym.Configuration;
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
    private readonly RectTransform root, canvas;
    private readonly Text caption;
    private readonly Image frame;
    private readonly PromptStrip strip;
    private readonly PromptDevice device = new();
    private Selection? current;
    private Layout layout;
    private int confirmed;
    private double until;
    private float direction;

    private readonly record struct Layout(StripPosition Position, bool AboveSpeed, float Opacity, float Width);

    internal PinDisplay(RectTransform canvas, JournalArt art, Settings settings) {
        this.art = art;
        this.canvas = canvas;
        this.settings = settings;
        root = Column(canvas, "Pinned inputs", 4, 10);
        frame = root.Backboard();
        frame.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var fit = root.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        caption = art.Text(root, "", 20, Gold, TextAnchor.MiddleCenter);
        caption.gameObject.AddComponent<Shadow>();
        strip = new PromptStrip(root, art, true);
        root.SetVisible(false);
    }

    /// <summary>
    /// Freeze the direction at the confirmed input. Turning during the fade must not flip the prompt.
    /// </summary>
    internal void Highlight(int done, bool complete) {
        confirmed = complete ? int.MaxValue : done;
        if (confirmed == 0) return;
        until = Time.timeAsDouble + (complete ? .5 : .8);
        direction = InputHandler.SilentInstance?.inputActions is { } actions ? Control.Move.Read(actions) : 0;
    }

    internal void Update(HeroController? hero, bool speedVisible) {
        if (settings.Pinned is not { } pin || !Runtime.ShowHud(hero, pin.Technique.Rooms != RoomScope.WithinRoom)) {
            Hide();
            return;
        }

        bool rebind = device.Changed() || current != pin;
        if (rebind) {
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
        var next = new Layout(position, overlaps, settings.BackgroundOpacity.Value, canvas.rect.width);
        if (rebind || layout != next) Place(next);
        current = pin;
        strip.Highlight(Time.timeAsDouble <= until ? confirmed : 0, direction);
    }

    private void Place(Layout next) {
        layout = next;
        root.SetVisible(true);
        var bottom = next.AboveSpeed ? SpeedPanel.TopEdge + 12 : 24;
        var (anchor, offset) = next.Position switch {
            StripPosition.BottomCenter => (Bottom, new Vector2(0, 20)),
            StripPosition.BottomLeft => (Vector2.zero, new Vector2(28, bottom)),
            StripPosition.BottomRight => (Vector2.right, new Vector2(-28, bottom)),
            _ => (Top, new Vector2(0, -20))
        };
        root.anchorMin = root.anchorMax = root.pivot = anchor;
        LayoutRebuilder.ForceRebuildLayoutImmediate(root);
        float width = Mathf.Min(next.Width - 56, LayoutUtility.GetPreferredWidth(root));
        if (anchor == Top) {
            // Keep long pins between the health masks and corner feedback. On narrow
            // displays the whole row fits below the masks instead.
            const int results = ResultTile.Width + 40;
            float minimum = LayoutUtility.GetMinWidth(root);
            int left = 690;
            if (next.Width - left - results < minimum) {
                offset.y = -222;
                left = 28;
            }
            float available = next.Width - left - results;
            if (available >= minimum) {
                width = Mathf.Min(width, available);
                float inset = (next.Width - width) / 2;
                offset.x = Mathf.Clamp(0, left - inset, inset - results);
            }
        }

        root.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        root.anchoredPosition = offset;
        frame.sprite = art.Backboard;
        frame.enabled = next.Opacity > 0;
        frame.color = new Color(0, 0, 0, next.Opacity * .01f);
    }

    internal void Hide() {
        if (current == null) return;
        current = null;
        device.Dispose();
        root.SetVisible(false);
    }

    public void Dispose() => device.Dispose();
}
