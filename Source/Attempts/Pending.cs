namespace SpeedrunGym.Attempts;

internal struct Pending<T> {
    internal bool Active { get; private set; }
    internal Tick At { get; private set; }
    internal T Value { get; private set; }

    internal void Set(Tick now, T value) {
        Active = true;
        At = now;
        Value = value;
    }

    internal void Clear() => this = default;
}
