namespace SpeedrunGym.Gameplay;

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
