using System;
using SpeedrunGym.Attempts;

namespace SpeedrunGym.Combat;

internal sealed class AirActions {
    internal ChainGroup Binding { get; } = new();
    internal ChainGroup Brew { get; } = new();
    internal bool Enabled => Binding.Enabled || Brew.Enabled;

    internal event Action<DashObservation, bool>? Dashed;
    internal event Action<Tick>? Jumped;
    internal event Action? Landed;
    internal event Action<Tick>? Bound, Drinking, Consumed;

    internal void OnDash(in DashObservation dash, bool isBinding) => Dashed?.Invoke(dash, isBinding);
    internal void OnJump(Tick now) => Jumped?.Invoke(now);
    internal void OnLanding() => Landed?.Invoke();

    internal void OnBrew(Tick now, bool airborne) {
        if (airborne) Drinking?.Invoke(now);
        else Brew.Reset();
    }

    internal void Burst(Tick now, bool airborne) {
        if (airborne) Consumed?.Invoke(now);
        else Brew.Reset();
    }

    internal void Observe(Tick now, bool airborne, bool isBinding) {
        Binding.Expire(now);
        Brew.Expire(now);
        if (!airborne) Binding.Reset();
        else if (isBinding) Bound?.Invoke(now);
    }

    internal void Reset() {
        Binding.Reset();
        Brew.Reset();
    }
}
