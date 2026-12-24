using System;

namespace SpeedrunGym.Attempts;

internal struct Attempt<T> where T : struct, Enum {
    internal bool Active { get; private set; }
    internal T Stage { get; private set; }
    private Tick changed;

    internal void Begin(T stage, Tick now) {
        Active = true;
        changed = now;
        Stage = stage;
    }

    internal void Advance(T stage, Tick now) {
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

    internal bool Take(Tick now, double ms, out T value) {
        bool valid = Recent(now, ms);
        value = Value;
        Clear();
        return valid;
    }

    internal void Clear() => this = default;
}

internal struct ActionPair {
    internal bool First { get; private set; }
    internal bool Second { get; private set; }
    internal readonly bool Complete => First && Second;

    internal bool Accept(bool first) {
        if (first ? First : Second) return false;
        if (first) First = true;
        else Second = true;
        return true;
    }
}
