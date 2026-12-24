using SpeedrunGym.Events;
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
        chain.Sequence.Listen(signal, prompts, Stage.Next, Ability.None);

    internal static Step<T> When<T>(this ISequence chain, Signal<T> signal, params Prompt[] prompts) =>
        chain.Sequence.Listen(signal, prompts, Stage.Optional, Ability.None);

    internal static Step<T> During<T>(this ISequence chain, Signal<T> signal, params Prompt[] prompts) =>
        chain.Sequence.Listen(signal, prompts, Stage.Optional, Ability.None).If(_ => chain.Sequence.Running);

    internal static Step<T> Then<T>(this ISequence chain, Signal<T> signal, Ability requires, params Prompt[] prompts) =>
        chain.Sequence.Listen(signal, prompts, Stage.Next, requires);

    internal static T Until<T, TEvent>(this T chain, Signal<TEvent> signal) where T : ISequence {
        chain.Sequence.CancelOn(signal);
        return chain;
    }

    internal static T Until<T, TEvent>(this T chain, Signal<TEvent> signal, Prompt prompt, params Prompt[] prompts)
        where T : ISequence {
        chain.Sequence.CancelOn(signal, prompt, prompts);
        return chain;
    }
}
