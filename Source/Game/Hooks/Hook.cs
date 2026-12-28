using System;
using R3;

namespace SpeedrunGym.Game.Hooks;

/// <summary>
/// A patch can skip reading the game while its event has no listeners.
/// Only subscriptions own callbacks. A patch never needs a reference to a pattern.
/// </summary>
internal sealed class Hook<T>(Action? onIdle = null) where T : GameEvent {
    private event Action<T>? next;

    internal Observable<T> Events => field ??= Observable.FromEvent<T>(h => next += h, Unsubscribe);
    internal bool HasObservers => next != null;
    internal void Raise(T value) => next?.Invoke(value);

    private void Unsubscribe(Action<T> handler) {
        next -= handler;
        if (next == null) onIdle?.Invoke();
    }
}
