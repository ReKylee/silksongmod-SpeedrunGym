using System;

namespace SpeedrunGym.Movement;

internal readonly struct HeightReference(double center, double tolerance) {
    internal const float FullHeight = 5.483998f;
    internal static readonly HeightReference Full = new(FullHeight, .04);
    internal static readonly HeightReference Wall = new(FullHeight, 0);

    internal double Center { get; } = center;
    internal double Minimum => Math.Max(0, Center - tolerance);
    internal double Maximum => Center + tolerance;
}

internal struct JumpRise(float origin, bool held) {
    internal bool Held { get; private set; } = held;
    internal float Height { get; private set; }

    internal void Release() => Held = false;

    internal void Sample(float position) {
        float delta = position - origin;
        if (delta > Height && float.IsFinite(delta)) Height = delta;
    }
}

internal readonly struct ThrustProfile(float speed, float duration, float tick) {
    internal float Speed { get; } = speed;
    internal float Duration { get; } = duration;
    internal float Tick { get; } = tick;

    internal bool Matches(ThrustProfile other) => Speed == other.Speed && Duration == other.Duration && Tick == other.Tick;

    // The game applies thrust at zero and on an exact match. Match its float accumulation.
    internal float? EndTime() {
        if (!(Duration > 0 && Tick > 0 && Duration / Tick <= 4096) || !float.IsFinite(Tick)) return null;
        float elapsed = 0;
        do elapsed += Tick;
        while (elapsed <= Duration);
        return elapsed;
    }

    internal HeightReference? Target(double marginMs) {
        if (EndTime() is not { } end || !float.IsFinite(Speed) || Speed <= 0) return null;
        return new HeightReference(Speed * end, Speed * marginMs * .001);
    }
}
