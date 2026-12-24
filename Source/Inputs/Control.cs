using System;

namespace SpeedrunGym.Inputs;

internal enum Control { Jump, Dash, Attack, Cast, QuickCast, Harpoon, Up, Down, Left, Right, Move }

internal enum QueuedAction {
    Jump = Control.Jump,
    Dash = Control.Dash,
    Attack = Control.Attack,
    QuickCast = Control.QuickCast
}

[Flags]
internal enum Watch {
    None = 0,
    Jump = 1 << (int)Control.Jump,
    Dash = 1 << (int)Control.Dash,
    Attack = 1 << (int)Control.Attack,
    QuickCast = 1 << (int)Control.QuickCast,
    Move = 1 << (int)Control.Move,
}

internal enum Edge { None, Pressed, Released }

internal readonly struct ButtonState(bool held, Edge edge) {
    internal bool Held { get; } = held;
    internal Edge Edge { get; } = edge;
    internal bool Pressed => Edge == Edge.Pressed;
    internal bool Released => Edge == Edge.Released;
}

internal struct ButtonTracker {
    private bool primed, waitForHold;
    private bool physical;
    internal ButtonState Current { get; private set; }

    internal void Sample(bool held, bool knownPhysical) {
        physical = knownPhysical;
        var edge = Edge.None;
        if (primed && !waitForHold && Current.Held != held)
            edge = held ? Edge.Pressed : Edge.Released;
        primed = true;
        if (held) waitForHold = false;
        Current = new(held, edge);
    }

    internal bool Cleared() {
        if (physical) return false;
        waitForHold |= Current.Held;
        return true;
    }
}
