using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Movement;

internal struct StepBuffer {
    private Tick? dashRelease;
    internal bool Buffered { get; private set; }
    internal readonly bool Released => dashRelease.HasValue;

    internal void Observe(Tick now, Edge dash, Edge jump, bool groundDash) {
        if (dash != Edge.None) {
            this = default;
            if (dash == Edge.Released && groundDash) dashRelease = now;
        }
        if (!Released) return;
        if (jump == Edge.Pressed) Buffered = groundDash;
        if (jump == Edge.Released || !groundDash && !Buffered || !now.Within(dashRelease, 400)) this = default;
    }

    internal bool Consume(Tick now) {
        bool accepted = Buffered && now.Within(dashRelease, 400);
        this = default;
        return accepted;
    }
}
