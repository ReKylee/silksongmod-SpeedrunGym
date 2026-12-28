using System;

namespace SpeedrunGym.Game;

internal sealed record ButtonChange(double Time, ulong InputTick, bool Pressed, bool Grounded, bool Dashing)
    : GameAction(Time, InputTick) {
    internal bool GroundDashing => Grounded && Dashing;

    // Wall jumps and standalone Jump practice measure the same airborne release and press.
    internal bool CanMeasureJumpRepress => !Grounded && !Dashing;
    internal static readonly TimeSpan JumpRepressWindow = TimeSpan.FromMilliseconds(250);
}
