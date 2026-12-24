using SpeedrunGym.Attempts;

namespace SpeedrunGym.Gameplay;

internal enum Direction { Side, Up, Down }

internal readonly struct Swing(Tick time, Direction direction, bool airborne, bool facingRight, float cooldown) {
    internal Tick Time => time;
    internal bool Sideways => direction == Direction.Side;
    internal bool Downward => direction == Direction.Down;
    internal bool Airborne => airborne;
    internal bool FacingRight => facingRight;
    internal float Cooldown => cooldown;
}
