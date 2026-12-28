using System;
using UnityEngine;
using SpeedrunGym.Game;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Sequences;
using SpeedrunGym.Tools;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Display;

/// <summary>
/// Owns the in-game canvas. Hiding a result here leaves the player's history intact.
/// </summary>
internal sealed class PracticeHud : IDisposable {
    private readonly RectTransform canvas = Widgets.Layer("Practice feedback", 100);
    private readonly Settings settings;
    private readonly FeedbackStack cards;
    private readonly RulerView ruler;
    private readonly PinDisplay pin;
    private readonly SpeedPanel speedometer;
    private RulerSnapshot flight;
    private Camera? camera;
    private float nextCameraCheck;

    internal PracticeHud(Settings settings, JournalArt art) {
        this.settings = settings;
        try {
            cards = new FeedbackStack(canvas, art, settings);
            ruler = new RulerView(canvas, art);
            pin = new PinDisplay(canvas, art, settings);
            speedometer = new SpeedPanel(canvas, art);
            Canvas.preWillRenderCanvases += PlaceOverlays;
        } catch {
            Object.Destroy(canvas.gameObject);
            throw;
        }
    }

    internal void Show(Result result) {
        if (result.Outcome == Outcome.Success && !settings.ShowGood.Value) return;
        if (result.Outcome == Outcome.Observed && !settings.ShowObserved.Value) return;
        cards.Show(result);
    }

    internal void Notice(string title, string message) {
        if (settings.ShowObserved.Value) cards.Notice(title, message);
    }

    /// <summary>
    /// Refreshes the HUD after the hero moves. Pass the pinned sequence's completed
    /// action count in <paramref name="done"/> and its horizontal input in <paramref name="direction"/>.
    /// The ruler and world cues wait for the camera's final position before drawing.
    /// </summary>
    internal void Update(HeroController? hero, bool paused, RulerSnapshot snapshot, SpeedReading speed,
        int done, float direction) {
        if (flight.Visible && !snapshot.Visible) ruler.Hide();
        flight = snapshot;
        cards.Advance(paused);
        speedometer.Show(paused ? default : speed, settings);
        if (paused) pin.Hide();
        else pin.Update(hero, done, direction, speed.Visible);
    }

    private void PlaceOverlays() {
        if (!flight.Visible && !cards.HasAnchors) return;
        if (!canvas) return;
        try {
            if ((!camera || !camera!.isActiveAndEnabled) && Time.unscaledTime >= nextCameraCheck) {
                var rig = GameCameras.SilentInstance;
                camera = rig ? rig.mainCamera : null;
                if (!camera || !camera!.isActiveAndEnabled) camera = Camera.main;
                nextCameraCheck = Time.unscaledTime + .5f;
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
        nextCameraCheck = 0;
        flight = default;
        cards.Clear();
        ruler.Hide();
        pin.Hide();
        speedometer.Hide();
    }

    public void Dispose() {
        Canvas.preWillRenderCanvases -= PlaceOverlays;
        pin.Dispose();
        if (canvas) Object.Destroy(canvas.gameObject);
    }
}

/// <summary>
/// Maps world positions to the HUD canvas for the current render pass.
/// </summary>
internal readonly struct Projection(RectTransform canvas, Camera? camera) {
    internal Rect Bounds { get; } = canvas.rect;

    /// <summary>
    /// Returns false when the camera is unavailable or <paramref name="world"/> is behind it.
    /// Points outside <see cref="Bounds"/> still project so callers can clamp them to the screen.
    /// </summary>
    internal bool Locate(Vector3 world, out Vector2 local) {
        local = default;
        if (!camera || !camera!.isActiveAndEnabled) return false;
        var pixel = camera.WorldToScreenPoint(world);
        // The HUD is a screen-space overlay, so its local conversion uses no camera.
        return pixel.z > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvas, pixel, null, out local);
    }
}
