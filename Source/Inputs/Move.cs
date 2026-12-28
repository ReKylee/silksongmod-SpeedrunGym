using System;
using R3;
using SpeedrunGym.Game;
using SpeedrunGym.Sequences;

namespace SpeedrunGym.Inputs;

/// <summary>
/// A single game event in a pattern. The height guide and other hooks can subscribe
/// to <see cref="Events"/> without creating a recognizer.
/// </summary>
internal record Move<T> : Pattern<T> where T : GameEvent {
    internal Observable<T> Events { get; }

    internal Move(Observable<T> events, params Prompt[] prompts) : this(events, null, prompts) { }

    internal Move(Observable<T> events, InputTiming? timing, params Prompt[] prompts)
        : base(1, (machine, start, end, _, accept) => machine.Connect(start, end, events, accept, timing)) {
        Events = events;
        Prompts = prompts;
    }
}

/// <summary>
/// A move reported by a game patch. Copies made with <see langword="with"/> keep
/// the same event stream, including any timing measured before delivery.
/// </summary>
internal sealed record Hook<T> : Move<T> where T : GameEvent {
    private readonly Listeners listeners;

    internal Hook(params Prompt[] prompts) : this(new Listeners(), null, null, prompts) { }

    internal Hook(Func<Observable<T>, Observable<T>> observe, InputTiming? timing = null, params Prompt[] prompts)
        : this(new Listeners(), observe, timing, prompts) { }

    private Hook(Listeners listeners, Func<Observable<T>, Observable<T>>? observe, InputTiming? timing, Prompt[] prompts)
        : base(observe?.Invoke(listeners.Events) ?? listeners.Events, timing, prompts) => this.listeners = listeners;

    internal bool HasObservers => listeners.Next != null;
    internal void Raise(T value) => listeners.Next?.Invoke(value);

    // Copies of a move share this subscription list. Patches can skip sampling when it is empty.
    private sealed class Listeners {
        internal Action<T>? Next;
        internal Observable<T> Events => Observable.FromEvent<T>(h => Next += h, h => Next -= h);
    }
}
