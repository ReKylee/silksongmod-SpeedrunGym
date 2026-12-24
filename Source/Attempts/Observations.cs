namespace SpeedrunGym.Attempts;

internal enum Swing { Side, Up, Down }

internal readonly struct AttackObservation(Tick time, Swing direction, bool airborne, bool facingRight, float cooldown) {
    internal Tick Time { get; } = time;
    internal Swing Direction { get; } = direction;
    internal bool Airborne { get; } = airborne;
    internal bool FacingRight { get; } = facingRight;
    internal float Cooldown { get; } = cooldown;
}

internal readonly struct DashObservation(Tick time, bool airborne, bool downward, bool facingRight, bool grounded,
    bool airDash, float cooldown, bool attackQueued) {
    internal Tick Time { get; } = time;
    internal bool Airborne { get; } = airborne;
    internal bool Downward { get; } = downward;
    internal bool FacingRight { get; } = facingRight;
    internal bool Grounded { get; } = grounded;
    internal bool AirDash { get; } = airDash;
    internal float Cooldown { get; } = cooldown;
    internal bool AttackQueued { get; } = attackQueued;
}
