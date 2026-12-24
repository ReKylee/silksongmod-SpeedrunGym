using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Gameplay;

internal readonly struct JumpPress(Edge edge, Interval? delay = null, Interval? gap = null) {
    internal Edge Edge => edge;
    internal Interval? Delay => delay;
    internal Interval? Gap => gap;
}

internal sealed class JumpPresses {
    private RepressWindow window;
    private bool airborneRelease, deferred;

    internal JumpPresses(Signal<Tick> landed) => landed.Observe(now => Clear(now));

    internal Signal<Tick> AirRelease { get; } = new();
    internal Signal<Tick> ReleaseLost { get; } = new();
    internal Signal<(Interval Delay, Interval Gap, bool Merged)> Repressed { get; } = new();

    internal bool Observed => Repressed.Observed || AirRelease.Observed || ReleaseLost.Observed;
    internal bool WaitingForRepress => window.Release.HasValue;
    internal bool Pending => window.Delay.HasValue;
    internal Interval? Delay => window.Delay;

    internal JumpPress Sample(Tick now, Edge edge, bool airborne, bool dip, bool defer) {
        if (edge == Edge.None && !WaitingForRepress) return default;
        if (edge != Edge.None && Pending) Clear(now);
        if (!airborne && !dip) {
            Clear(now);
            return new(edge);
        }
        if (edge == Edge.Released) {
            airborneRelease = airborne;
            if (airborne) AirRelease.Emit(now);
        }
        if (!window.Observe(now, edge, dip ? 1500 : 250)) {
            if (airborneRelease && !window.Release.HasValue) Clear(now);
            return new(edge);
        }

        var press = new JumpPress(edge, window.Delay, window.Gap);
        if (airborneRelease) {
            if (airborne && window.Gap is { Milliseconds: <= 250 } gap) {
                deferred = defer;
                if (!defer) Repressed.Emit((window.Delay!.Value, gap, false));
            }
            else ReleaseLost.Emit(now);
        }
        airborneRelease = false;
        return press;
    }

    // Only a real wall launch can tell us if this repress belongs on the cling card.
    internal void Clear(Tick now, bool merged = false) {
        if (deferred) Repressed.Emit((window.Delay!.Value, window.Gap!.Value, merged));
        if (airborneRelease) ReleaseLost.Emit(now);
        Reset();
    }

    internal void Reset() {
        window.Reset();
        deferred = airborneRelease = false;
    }
}
