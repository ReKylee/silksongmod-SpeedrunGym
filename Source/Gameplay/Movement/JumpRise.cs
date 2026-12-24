namespace SpeedrunGym.Gameplay;

internal struct JumpRise(float origin, bool held) {
    internal bool Held { get; private set; } = held;
    internal float Height { get; private set; }

    internal void Release() => Held = false;

    internal void Sample(float position) {
        float delta = position - origin;
        if (delta > Height && float.IsFinite(delta)) Height = delta;
    }
}
