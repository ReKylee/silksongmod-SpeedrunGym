using System;
using UnityEngine;
using SpeedrunGym.Configuration;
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
    private readonly Training training;
    private readonly FeedbackStack cards;
    private readonly RulerView ruler;
    private PinDisplay Pin { get; }
    private readonly SpeedPanel speedometer;
    private RulerSnapshot flight;
    private Camera? camera;
    private float nextCameraCheck;

    internal PracticeHud(Settings settings, JournalArt art, Training training) {
        this.settings = settings;
        this.training = training;
        try {
            cards = new FeedbackStack(canvas, art, settings);
            ruler = new RulerView(canvas, art);
            Pin = new PinDisplay(canvas, art, settings);
            speedometer = new SpeedPanel(canvas, art);
            Canvas.preWillRenderCanvases += PlaceOverlays;
            training.PinProgress += Pin.Highlight;
            training.Gains.StepGain += cards.ShowGain;
            training.History.Recorded += Show;
        } catch {
            Object.Destroy(canvas.gameObject);
            throw;
        }
    }

    private void Show(Result result) {
        if (result.Outcome == Outcome.Success && !settings.ShowGood.Value) return;
        if (result.Outcome == Outcome.Observed && !settings.ShowObserved.Value) return;
        try { cards.Show(result); }
        catch (Exception error) { Log.Error("Could not show practice feedback", error); }
    }

    /// <summary>
    /// The ruler and world cues wait for the camera's final position before drawing.
    /// </summary>
    internal void Update(HeroController? hero, bool paused, RulerSnapshot snapshot, SpeedReading speed) {
        if (flight.Visible && !snapshot.Visible) ruler.Hide();
        flight = snapshot;
        cards.Advance(paused);
        speedometer.Show(paused ? default : speed, settings);
        if (paused) Pin.Hide();
        else Pin.Update(hero, speed.Visible);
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
        Pin.Hide();
        speedometer.Hide();
    }

    public void Dispose() {
        training.History.Recorded -= Show;
        training.Gains.StepGain -= cards.ShowGain;
        training.PinProgress -= Pin.Highlight;
        Canvas.preWillRenderCanvases -= PlaceOverlays;
        Pin.Dispose();
        if (canvas) Object.Destroy(canvas.gameObject);
    }
}
