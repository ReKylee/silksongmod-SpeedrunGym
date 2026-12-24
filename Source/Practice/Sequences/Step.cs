using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Practice.Sequences;

internal interface ISequence {
    Sequence Route { get; }
}

internal static class Composition {
    internal static Step<T> Then<T>(this ISequence chain, Signal<T> signal, params Prompt[] prompts) =>
        chain.Route.Listen(signal, prompts, Stage.Next);

    internal static Step<T> When<T>(this ISequence chain, Signal<T> signal, params Prompt[] prompts) =>
        chain.Route.Listen(signal, prompts, Stage.Optional);

    internal static T Until<T, TEvent>(this T chain, Signal<TEvent> signal) where T : ISequence {
        chain.Route.CancelOn(signal);
        return chain;
    }
}

internal enum Stage { Start, Next, Optional }

internal class Step {
    internal bool Required { get; }
    internal Ability Requires { get; }
    internal Action<TimingRule>? Targets;
    internal ulong Mask { get; }
    internal Prompt[] Prompts { get; }

    internal Step(Prompt[] prompts, int index, bool required = false, Ability requires = Ability.None) {
        Required = required;
        Mask = 1UL << index;
        Prompts = prompts;
        Requires = requires;
        foreach (var prompt in prompts)
            if (prompt.Key != null) Requires |= prompt.Key.Requires;
    }
}

internal sealed class Step<T>(Sequence route, Stage stage, ulong previous, Prompt[] prompts, int index, Ability requires = Ability.None)
    : Step(prompts, index, stage != Stage.Optional, requires), ISequence {
    public Sequence Route => route;
    private Action<T>? continuations;

    internal void Continue(Action<T> next) => continuations += next;
    private Predicate<T>? condition;
    private Action<T>? accepted, measure;
    private Action<T>? pair;
    private int received = -1, partner = -1;
    internal bool HasValue => route.Running && received == route.Attempt;
    internal bool HasPartner => route.Running && partner == route.Attempt;

    internal Step<T> If(Predicate<T> match) {
        condition = match;
        return this;
    }

    internal Step<T> Time(Metric metric, Func<T, Interval?> delay, string correction) {
        void Register(TimingRule timing) => timing.Require(metric, correction);
        Targets += Register;
        if (route.Entry is { } entry) Register(entry.Timing);
        return Collect(value => Measure.Time(metric, delay(value)));
    }

    internal Step<T> Collect(Func<T, Measure?> sample) {
        measure += value => route.Measure(sample(value));
        return this;
    }

    internal Step<T> Await(ActionTiming timing, int withinMs = 0) {
        accepted += _ => route.Await(timing, withinMs);
        return this;
    }

    internal Step<T> Time(Metric metric, string correction) => Time(metric, _ => route.Delay, correction);

    internal Step<T> Do(Action<T> action) {
        accepted += action;
        return this;
    }
    internal Step<T> Duration() => Collect(_ => Measure.Time(Metric.Duration, route.Elapsed));

    internal void Finish(string message, string? compact = null) => Do(_ => route.Complete(message, compact));

    // Either half may arrive first. Retain the timed observation until its partner arrives.
    internal Step<T> Together<TOther>(Signal<TOther> other) {
        T held = default!;
        pair = value => {
            if (HasValue) return;
            route.CloseTiming();
            held = value;
            received = route.Attempt;
            if (partner == received) Accept(value);
        };
        route.On(other, _ => {
            if (!route.Ready(previous)) return;
            partner = route.Attempt;
            if (received == partner) Accept(held);
        });
        return this;
    }

    internal void Receive(T value) {
        if (stage == Stage.Next && !route.Ready(previous)) return;
        if (condition != null && !condition(value)) return;
        if (pair != null) pair(value);
        else Accept(value);
    }

    private void Accept(T value) {
        route.Advance(stage, Mask);
        measure?.Invoke(value);
        continuations?.Invoke(value);
        accepted?.Invoke(value);
        if (continuations != null && route.Running && route.Steps[^1] == this) route.Confirm();
    }
}
