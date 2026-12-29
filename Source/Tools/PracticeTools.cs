using System;
using SpeedrunGym.Configuration;
using SpeedrunGym.Game;
using UnityEngine;

namespace SpeedrunGym.Tools;

/// <summary>
/// Speed in world units per second. A default reading hides the speedometer.
/// </summary>
internal readonly record struct SpeedReading(float Current, float Top) {
    internal bool Visible { get; } = true;
}

/// <summary>
/// Owns the practice tools for one plugin instance. Room changes clear local state but keep speed records.
/// </summary>
internal sealed class PracticeTools : IDisposable {
    private readonly Settings settings;
    private readonly CrawEncounter craw;
    private float horizontalPeak;
    private float totalPeak;

    internal EnemyTint Tint { get; } = new();
    internal PracticeTargets Targets { get; }

    internal PracticeTools(MonoBehaviour host, Settings settings) {
        this.settings = settings;
        Targets = new PracticeTargets(host, settings);
        craw = new CrawEncounter(settings);
        CrawEncounter.DiveChoice.Choose = craw.ChooseDive;
        TargetContact.ReadMode = () => Targets.Contact;
        ConfigureTint();
    }

    private void ConfigureTint() => Tint.Configure(settings.TintEnabled.Value, settings.TintColor.Value);

    /// <summary>
    /// Records both peaks on each physics tick so changing the display mode keeps the correct record.
    /// The HUD can also sample the latest velocity after the game handles input.
    /// </summary>
    internal SpeedReading Speed(HeroController? hero) {
        if (!settings.SpeedEnabled.Value || !Runtime.ShowHud(hero)) return default;

        // Damage can freeze physics or move Hornet to a respawn point. Neither sets a speed record.
        var state = hero.cState;
        var body = hero.Body;
        bool moving = Time.timeScale > 0 && body && body.simulated && !state.hazardDeath && !state.hazardRespawning;
        var velocity = moving ? body!.linearVelocity : Vector2.zero;
        float total = velocity.magnitude;
        if (!float.IsFinite(total)) return default;
        float horizontal = Mathf.Abs(velocity.x);
        if (!state.recoiling && !state.recoilFrozen) {
            horizontalPeak = Mathf.Max(horizontalPeak, horizontal);
            totalPeak = Mathf.Max(totalPeak, total);
        }
        return settings.SpeedMode.Value == SpeedMeasurement.Horizontal
            ? new SpeedReading(horizontal, horizontalPeak)
            : new SpeedReading(total, totalPeak);
    }

    internal void ResetTop() => horizontalPeak = totalPeak = 0;

    /// <summary>
    /// Applies changes immediately, including while the journal has paused the game.
    /// </summary>
    internal void Changed(object entry) {
        if (entry == settings.Craw) craw.Reset();
        if (entry == settings.TintEnabled || entry == settings.TintColor) ConfigureTint();
        Targets.Changed(entry);
    }

    internal void Leave(bool changingRoom) {
        if (changingRoom) Targets.DespawnAll();
        else Targets.CancelPending();
        craw.Reset();
        Tint.Reset();
    }

    public void Dispose() {
        // A replacement plugin may have installed its callbacks before this instance shuts down.
        if (CrawEncounter.DiveChoice.Choose == craw.ChooseDive) {
            CrawEncounter.DiveChoice.Choose = null;
            TargetContact.ReadMode = null;
        }
        Tint.Dispose();
        Targets.Dispose();
    }
}
