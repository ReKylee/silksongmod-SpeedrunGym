using System;

namespace SpeedrunGym.Movement;

internal enum Barrier { Wall, Low, High, Overhang, Short, Blocked, Conveyor, Clamber, Body }

internal readonly struct Obstacle(Barrier kind, float? gap = null, bool accelerating = false) {
    internal Barrier Kind { get; } = kind;
    internal float? Gap { get; } = gap;
    internal bool Accelerating { get; } = accelerating;
}

internal sealed class MantleContact {
    private Obstacle? obstacle;

    internal bool Enabled { get; set; }
    internal event Action? Approached, Cancelled;
    internal event Action<float?>? Lifted;
    internal event Action<Obstacle, bool>? Blocked;

    internal void Begin() {
        obstacle = null;
        Approached?.Invoke();
    }

    internal void Reset() {
        obstacle = null;
        Cancelled?.Invoke();
    }

    internal void Check(Obstacle? face, bool hit, bool blocked, bool conveyor, bool high) {
        obstacle = !hit ? face
            : blocked ? new Obstacle(Barrier.Clamber)
            : conveyor ? new Obstacle(Barrier.Conveyor)
            : high ? face ?? new Obstacle(Barrier.Body)
            : null;
    }

    internal void Lift(float? clearance) => Lifted?.Invoke(clearance);

    internal void End(bool mantled) {
        if (obstacle is { } face && face.Kind != Barrier.Wall) Blocked?.Invoke(face, mantled);
        Reset();
    }
}
