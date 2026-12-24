using SpeedrunGym.Attempts;

namespace SpeedrunGym.Gameplay;

internal enum CastOrigin { None, Pogo, SprintAttack }

internal readonly struct CastInput(bool neutral, bool clear, bool buffered, Interval? delay) {
    internal bool Neutral { get; } = neutral;
    internal bool Clear { get; } = clear;
    internal bool Buffered { get; } = buffered;
    internal Interval? Delay { get; } = delay;
}

internal readonly struct SpearCast(CastOrigin origin, CastInput? input, bool turning,
    Interval? landingOffset, bool released, bool hit, bool wall) {
    internal CastOrigin Origin { get; } = origin;
    internal bool? Neutral => input?.Neutral;
    internal bool? Clear => input?.Clear;
    internal bool Buffered => input?.Buffered ?? false;
    internal Interval? Delay => input?.Delay;
    internal bool Turning { get; } = turning;
    internal Interval? LandingOffset { get; } = landingOffset;
    internal bool Released { get; } = released;
    internal bool Hit { get; } = hit;
    internal bool Wall { get; } = wall;
}
