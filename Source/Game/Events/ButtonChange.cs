namespace SpeedrunGym.Game;

internal sealed record ButtonChange(double Time, ulong InputTick, bool Pressed, bool Grounded, bool Dashing)
    : GameAction(Time, InputTick) {
    internal bool GroundDashing => Grounded && Dashing;
}
