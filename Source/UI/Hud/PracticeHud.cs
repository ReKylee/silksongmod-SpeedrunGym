using SpeedrunGym.Inputs;
using System;
using Object = UnityEngine.Object;
using UnityEngine.UI;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice.Sequences;
using SpeedrunGym.Practice;
using SpeedrunGym.Tools;
using static SpeedrunGym.UI.Widgets;

namespace SpeedrunGym.UI.Hud;

internal sealed class PracticeHud : IDisposable {
    private readonly RectTransform canvas = Layer("Practice feedback", 100);
    private readonly Settings settings;
    private readonly PracticeSession session;
    private readonly FeedbackStack cards;
    private readonly RulerView ruler;
    private readonly PinDisplay pin;
    private readonly SpeedPanel velocity;
    private Camera? camera;
    private float retry;
    private RulerSnapshot flight;

    internal PracticeHud(Settings settings, PracticeSession session, JournalArt art, PlayerInputReader inputs) {
        this.settings = settings;
        this.session = session;
        try {
            cards = new FeedbackStack(canvas, art, settings);
            ruler = new RulerView(canvas, art);
            pin = new PinDisplay(canvas, art, settings, inputs);
            velocity = new SpeedPanel(canvas, art);
            Canvas.preWillRenderCanvases += Render;
            session.Feedback += Show;
        } catch {
            Object.Destroy(canvas.gameObject);
            throw;
        }
    }

    private void Show(Result result) {
        if (result.Verdict == Verdict.Good && !settings.ShowGood.Value ||
            result.Verdict == Verdict.Observed && !settings.ShowObserved.Value) return;
        var entry = result.Technique;
        try { cards.Add(entry.Name, result.Message, entry.ShortName, result); }
        catch (Exception error) { Log.Error(error); }
    }

    internal void Notice(string title, string message) {
        if (settings.ShowObserved.Value) cards.Add(title, message, title);
    }

    internal void Update(HeroController? hero, bool paused, RulerSnapshot snapshot, SpeedReading speed) {
        flight = snapshot;
        if (!flight.Visible) ruler.Hide();
        cards.Step(paused ? 0 : Time.unscaledDeltaTime);
        velocity.Show(speed, settings);
        if (!paused && session.Enabled && session.Pin is { Missing: Ability.None } sequence && sequence.Technique is { } entry && CanDisplay(hero, entry))
            pin.Show(sequence, speed.Visible);
        else pin.Hide();
    }

    private static bool CanDisplay(HeroController? hero, Technique entry) {
        if (Runtime.Playable(hero)) return true;
        return entry.ShowDuringTransition && hero && hero!.isActiveAndEnabled
            && hero.cState is { transitioning: true, dead: false, isPaused: false };
    }

    private void Render() {
        if (!canvas || (!flight.Visible && !cards.HasAnchors)) return;
        try {
            if ((!camera || !camera!.isActiveAndEnabled) && Time.unscaledTime >= retry) {
                retry = Time.unscaledTime + .5f;
                var rig = GameCameras.SilentInstance;
                camera = rig ? rig.mainCamera : Camera.main;
            }
            var view = new Projection(canvas, camera);
            if (cards.HasAnchors) cards.PlaceWorld(view);
            if (flight.Visible) ruler.Draw(view, HeroController.UnsafeInstance, flight, settings.ShowHead.Value);
        } catch (Exception error) {
            Clear();
            Log.Error("Could not place practice feedback", error);
        }
    }

    internal void Clear() {
        camera = null;
        retry = 0;
        flight = default;
        cards.Clear();
        ruler.Hide();
        pin.Hide();
    }

    public void Dispose() {
        session.Feedback -= Show;
        Canvas.preWillRenderCanvases -= Render;
        pin.Hide();
        if (canvas) Object.Destroy(canvas.gameObject);
    }
}

internal readonly struct Projection(RectTransform canvas, Camera? camera) {
    internal Rect Bounds { get; } = canvas.rect;

    internal bool Locate(Vector3 world, out Vector2 local) {
        local = default;
        if (!camera || !camera!.isActiveAndEnabled) return false;
        Vector3 pixel = camera.WorldToScreenPoint(world);
        return pixel.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, pixel, null, out local);
    }
}

internal sealed class PinDisplay {
    private readonly JournalArt art;
    private readonly Settings settings;
    private readonly RectTransform root;
    private readonly Text caption;
    private readonly Image frame;
    private readonly PromptStrip strip;
    private readonly PlayerInputReader inputs;
    private int bindingRevision = -1;
    private Sequence? current;
    private StripPosition position;
    private float opacity;
    private bool reserveCorner;

    internal PinDisplay(RectTransform parent, JournalArt art, Settings settings, PlayerInputReader inputs) {
        this.inputs = inputs;
        this.art = art;
        this.settings = settings;
        root = Column(parent, "Pinned inputs", 4, 10);
        frame = root.Frame(art[Motif.Readout]);
        var fit = root.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        caption = art.Text(root, "", 20, Gold, TextAnchor.MiddleCenter);
        caption.gameObject.AddComponent<Shadow>();
        strip = new PromptStrip(root, art, inputs, true);
        root.SetVisible(false);
    }

    internal void Hide() {
        if (current == null) return;
        current = null;
        root.SetVisible(false);
    }

    internal void Show(Sequence sequence, bool speed) {
        var where = settings.PinPosition.Value;
        bool reserve = speed && ((where == StripPosition.BottomLeft && settings.SpeedPosition.Value == SpeedometerPosition.BottomLeft)
            || (where == StripPosition.BottomRight && settings.SpeedPosition.Value == SpeedometerPosition.BottomRight));
        if (inputs.BindingsChanged(ref bindingRevision) || current != sequence) {
            if (current == null) art.Refresh();
            caption.font = art.Heading;
            var name = sequence.Technique!.ShortName;
            caption.text = sequence.Label.Length == 0 ? name : $"{name} ({sequence.Label})";
            strip.Bind(sequence);
        }
        if (current == null || position != where || reserve != reserveCorner || opacity != settings.BackgroundOpacity.Value) {
            position = where;
            reserveCorner = reserve;
            opacity = settings.BackgroundOpacity.Value;
            float bottom = reserve ? 116 : 24;
            var (anchor, offset) = position switch {
                StripPosition.BottomCenter => (Bottom, new Vector2(0, 20)),
                StripPosition.BottomLeft => (Vector2.zero, new Vector2(28, bottom)),
                StripPosition.BottomRight => (Vector2.right, new Vector2(-28, bottom)),
                _ => (Top, new Vector2(0, -20))
            };
            root.anchorMin = root.anchorMax = root.pivot = anchor;
            root.anchoredPosition = offset;
            frame.enabled = opacity > 0;
            frame.color = new Color(1, 1, 1, opacity * .01f);
            root.SetVisible(true);
        }
        current = sequence;
        strip.Highlight(sequence.Matched);
    }
}

internal sealed class SpeedPanel {
    private readonly RectTransform root;
    private readonly Text mode, live, best;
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
            root.SetVisible(false);
            refreshAt = 0;
            return;
        }
        if (Time.unscaledTime < refreshAt) return;
        refreshAt = Time.unscaledTime + .1f;
        bool left = settings.SpeedPosition.Value == SpeedometerPosition.BottomLeft;
        root.At(left ? Vector2.zero : Vector2.right, left ? 28 : -28, 28, 232, 76);
        root.SetVisible(true);
        mode.text = settings.SpeedMode.Value == SpeedMeasurement.Horizontal ? "Horizontal speed" : "Total speed";
        Number(live, sample.Current, ref lastSpeed);
        Number(best, sample.Top, ref lastTop);
    }

    private static void Number(Text label, float value, ref float previous) {
        float rounded = Mathf.Round(value * 10) / 10;
        if (rounded == previous) return;
        previous = rounded;
        label.text = rounded.ToString(rounded < 1000 ? "0.0" : "0.##E+0", System.Globalization.CultureInfo.InvariantCulture);
    }
}
