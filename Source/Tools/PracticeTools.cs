using System;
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
    private readonly PracticeTargets targets;
    private float horizontalPeak;
    private float totalPeak;

    // Harmony patches can run during startup or after the plugin shuts down.
    internal static PracticeTools? Active { get; private set; }
    internal EnemyTint Tint { get; }
    internal CrawEncounter Craw { get; }
    internal DummyContactDamage? Contact => targets.Any ? settings.ContactDamage.Value : null;

    internal PracticeTools(MonoBehaviour host, Settings settings) {
        this.settings = settings;
        targets = new PracticeTargets(host, settings);
        Tint = new EnemyTint(settings);
        Craw = new CrawEncounter(settings);
        Active = this;
    }

    /// <summary>
    /// Places a dummy in front of Hornet once the reed asset loads. Leaving the room cancels the request.
    /// </summary>
    internal void Spawn() => targets.Spawn();

    internal void DespawnAll() => targets.DespawnAll();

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
        if (entry == settings.Craw) Craw.Reset();
        if (entry == settings.TintEnabled) Tint.Reset();
        if (entry == settings.ContactDamage || entry == settings.TakeKnockback) targets.ApplySettings();
    }

    internal void Leave() {
        targets.CancelPending();
        Craw.Reset();
        Tint.Reset();
    }

    public void Dispose() {
        if (ReferenceEquals(Active, this)) Active = null;
        Craw.Reset();
        Tint.Reset();
        targets.Dispose();
    }
}
