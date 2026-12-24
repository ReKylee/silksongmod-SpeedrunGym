using System;
using UnityEngine;
using SpeedrunGym.Game;

namespace SpeedrunGym.Tools;

internal readonly struct SpeedReading(float current, float top) {
    internal float Current { get; } = current;
    internal float Top { get; } = top;
    internal bool Visible { get; } = true;
}

internal struct SpeedSamples {
    private float horizontalPeak, totalPeak;

    internal SpeedReading Sample(HeroController? hero, SpeedMeasurement mode) {
        if (!Runtime.Playable(hero) || Time.timeScale <= 0 || !hero.rb2d || !hero.rb2d.simulated) return default;
        var velocity = hero.rb2d.linearVelocity;
        float horizontal = Mathf.Abs(velocity.x);
        float total = velocity.magnitude;
        if (!float.IsFinite(total)) return default;
        horizontalPeak = Math.Max(horizontalPeak, horizontal);
        totalPeak = Math.Max(totalPeak, total);
        return mode == SpeedMeasurement.Horizontal ? new(horizontal, horizontalPeak) : new(total, totalPeak);
    }
}

internal sealed class PracticeTools(MonoBehaviour host, Settings settings) : IDisposable {
    private readonly PracticeTargets targets = new(host, settings);
    private SpeedSamples speeds;
    internal EnemyTint Tint { get; } = new(settings);
    internal CrawEncounter Craw { get; } = new(settings);

    internal void Spawn() => targets.Spawn();
    internal void DespawnAll() => targets.DespawnAll();
    internal void ResetTop() => speeds = default;
    internal SpeedReading Speed(HeroController? hero) => settings.SpeedEnabled.Value
        ? speeds.Sample(hero, settings.SpeedMode.Value) : default;

    internal void Changed(object entry) {
        if (entry == settings.Craw) Craw.Reset();
        if (entry == settings.TintEnabled || entry == settings.TintColor) Tint.Reset();
        if (entry == settings.TakeKnockback || entry == settings.ContactDamage) targets.ApplySettings();
    }

    internal void Leave() {
        targets.CancelPending();
        Craw.Reset();
        Tint.Reset();
    }

    public void Dispose() {
        Leave();
        targets.Dispose();
    }
}
