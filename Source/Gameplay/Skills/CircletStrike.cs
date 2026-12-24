using SpeedrunGym.Attempts;

namespace SpeedrunGym.Gameplay;

internal readonly struct CircletStrike(CircletWindow strike) {
    private readonly uint targets = strike.Hits.Combinations;
    internal bool DoubleJump { get; } = strike.DoubleJump;
    internal bool Blocked { get; } = strike.Hits.Blocked;
    internal bool PogoDamage { get; } = strike.Hits.PogoDamage;
    internal int Damage { get; } = strike.Hits.CircletDamage;
    internal Interval? PogoDelay { get; } = strike.PogoDelay;
    internal Interval? Reopen { get; } = strike.Reopen;
    internal bool SameTarget(Strike required) => TargetHits.SameTarget(targets, required);
}

internal sealed class CircletWindow {
    internal TargetHits Hits { get; } = new();
    internal Tick Time;
    internal bool DoubleJump, FacingRight, Turned, Swung;
    internal Interval? Reopen, PogoDelay;
}
