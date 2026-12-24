using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Practice.Sequences;

internal interface ISequence {
    Sequence Sequence { get; }
}

internal static class Composition {
    internal static readonly Metric Duration = new("Duration", MetricFormat.Duration);
    internal static readonly Metric ReleaseGap = new("Release gap", MetricFormat.Duration);

    internal static Step<T> Then<T>(this ISequence chain, Signal<T> signal, params Prompt[] prompts) =>
        chain.Sequence.Listen(signal, prompts, Stage.Next);

    internal static Step<T> When<T>(this ISequence chain, Signal<T> signal, params Prompt[] prompts) =>
        chain.Sequence.Listen(signal, prompts, Stage.Optional);

    internal static T Until<T, TEvent>(this T chain, Signal<TEvent> signal) where T : ISequence {
        chain.Sequence.CancelOn(signal);
        return chain;
    }
}
