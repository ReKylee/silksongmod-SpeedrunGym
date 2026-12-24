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
    private SpeedReading horizontal, total;
    private HeroController? source;

    internal void Sample(HeroController? hero) {
        source = null;
        if (!Runtime.Playable(hero)) return;
        var body = hero.rb2d;
        if (!body || !body.simulated) return;
        var velocity = body.linearVelocity;
        float speed = velocity.magnitude;
        if (!float.IsFinite(speed)) return;
        float x = Mathf.Abs(velocity.x);
        horizontal = new(x, Math.Max(horizontal.Top, x));
        total = new(speed, Math.Max(total.Top, speed));
        source = hero;
    }

    internal readonly SpeedReading Read(HeroController? hero, SpeedMeasurement mode) =>
        source != null && source == hero
            ? mode == SpeedMeasurement.Horizontal ? horizontal : total
            : default;

    internal void Invalidate() => source = null;
}

internal sealed class PracticeTools(MonoBehaviour host, Settings settings) : IDisposable {
    internal PracticeTargets Targets { get; } = new(host, settings);
    internal SpeedSamples Speeds;
    internal EnemyTint Tint { get; } = new(settings);
    internal CrawEncounter Craw { get; } = new(settings);

    internal void ResetTop() => Speeds = default;
    internal SpeedReading Speed(HeroController? hero) =>
        settings.SpeedEnabled.Value ? Speeds.Read(hero, settings.SpeedMode.Value) : default;

    internal void Changed(object entry) {
        if (entry == settings.SpeedEnabled) Speeds.Invalidate();
        if (entry == settings.Craw) Craw.Reset();
        if (entry == settings.TintEnabled) Tint.Reset();
        if (entry == settings.TakeKnockback || entry == settings.ContactDamage) Targets.ApplySettings();
    }

    internal void Leave() {
        Speeds.Invalidate();
        Targets.CancelPending();
        Craw.Reset();
        Tint.Reset();
    }

    public void Dispose() {
        Leave();
        Targets.Dispose();
    }
}
