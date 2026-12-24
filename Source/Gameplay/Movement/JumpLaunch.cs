using SpeedrunGym.Attempts;

namespace SpeedrunGym.Gameplay;

internal readonly struct JumpLaunch(Tick time, bool sprint, bool together) {
    internal Tick Time => time;
    internal bool Sprint => sprint;
    internal bool Together => together;
}
