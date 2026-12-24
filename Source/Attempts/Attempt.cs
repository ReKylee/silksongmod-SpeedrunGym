using System;

namespace SpeedrunGym.Attempts;

internal struct Attempt<T> where T : struct, Enum {
    private Tick? changed;
    internal readonly bool Active => changed.HasValue;
    internal T Stage { get; private set; }

    internal void Enter(T stage, Tick now) {
        Stage = stage;
        changed = now;
    }

    internal readonly bool Expired(Tick now, double ms) => Active && !now.Within(changed, ms);
    internal void Reset() => this = default;
}

internal struct Pending<T> {
    internal bool Active { get; private set; }
    internal Tick At { get; private set; }
    internal T Value { get; private set; }

    internal void Set(Tick now, T value) {
        Active = true;
        At = now;
        Value = value;
    }

    internal readonly bool Recent(Tick now, double ms) => Active && now.Within(At, ms);
    internal void Clear() => this = default;
}
