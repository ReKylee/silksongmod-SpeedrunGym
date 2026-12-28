using R3;
using SpeedrunGym.Game;
using SpeedrunGym.Sequences;

namespace SpeedrunGym.Inputs;

/// <summary>
/// A single game event in a pattern. The height guide and other consumers can subscribe
/// to <see cref="Events"/> without creating a recognizer.
/// </summary>
internal sealed record Move<T> : Pattern<T> where T : GameEvent {
    internal Observable<T> Events { get; }

    internal Move(Observable<T> events, params Prompt[] prompts) : this(events, null, prompts) { }

    internal Move(Observable<T> events, InputTiming? timing, params Prompt[] prompts)
        : base(1, (machine, start, end, _, accept) => machine.Connect(start, end, events, accept, timing)) {
        Events = events;
        Prompts = prompts;
    }
}

internal static class ButtonPatterns {
    extension(Control control) {
        // Queued input can begin the wait for a confirmed action before the game accepts it.
        internal Move<ButtonChange> Pressed => new(control.Presses,
            control is Control.TimedKey { QueuesPress: true } key ? key.Timing : null, control.Press);

        internal Move<ButtonChange> Released => new(control.Releases, control.Release);
    }
}
