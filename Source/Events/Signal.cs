using System;

namespace SpeedrunGym.Events;

internal abstract class Signal {
    private int observers, tracking;
    internal bool Observed => observers > 0;
    internal bool Tracked => tracking > 0;

    internal void Change(int active, int scored) {
        observers += active;
        tracking += scored;
    }
}

internal sealed class Signal<T> : Signal {
    private Action<T>? handlers;
    internal event Action? Settled;

    internal (Signal<T> Match, Signal<T> Other) Split(Predicate<T> match) {
        var matched = new Signal<T>();
        var other = new Signal<T>();
        Observe(value => (match(value) ? matched : other).Emit(value));
        return (matched, other);
    }

    internal void Observe(Action<T> handler) {
        Change(1, 0);
        Listen(handler, false);
    }

    internal void Listen(Action<T> handler, bool continuation) {
        // Finish existing steps before the same event can open another attempt.
        handlers = continuation ? handler + handlers : handlers + handler;
    }

    internal void Emit(T value) {
        if (!Observed) return;
        handlers?.Invoke(value);
        Settled?.Invoke();
    }
}
