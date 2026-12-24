using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Practice.Sequences;

internal enum Stage { Start, Next, Optional }

internal class Step(Prompt[] prompts, int index, Ability requires) {
    internal Prompt[] Prompts => prompts;
    internal Ability Requires => requires;
    internal ulong Mask { get; } = 1UL << index;
    internal Action<TimingRule>? Targets;
}

internal sealed class Step<T>(Sequence sequence, Stage stage, ulong previous, Prompt[] prompts, int index, Ability requires)
    : Step(prompts, index, requires), ISequence {
    public Sequence Sequence => sequence;
    private Action<T>? continuations;

    internal void Continue(Action<T> next) => continuations += next;
    private Predicate<T>? condition;
    private Action<T>? accepted;
    private Action<T, Tick>? measure;
    private Action<T>? pair;
    private int received = -1, partner = -1;
    internal bool HasValue => sequence.Running && received == sequence.Attempt;
    internal bool HasPartner => sequence.Running && partner == sequence.Attempt;

    internal Step<T> If(Predicate<T> match) {
        condition = match;
        return this;
    }

    internal Step<T> Time(Metric metric, Func<T, Interval?> delay, string correction) {
        void Register(TimingRule timing) => timing.Require(metric, correction);
        Targets += Register;
        if (sequence.Technique is { } entry) Register(entry.Timing);
        return Collect(value => Measurement.Time(metric, delay(value)));
    }

    internal Step<T> Collect(Func<T, Measurement?> sample) {
        measure += (value, _) => sequence.Measure(sample(value));
        return this;
    }

    internal Step<T> Await(ActionTiming timing) {
        accepted += _ => sequence.Await(timing);
        return this;
    }

    internal Step<T> Time(Metric metric, string correction) => Time(metric, _ => sequence.Delay, correction);

    internal Step<T> Do(Action<T> action) {
        accepted += action;
        return this;
    }

    internal Step<T> Duration() {
        measure += (_, previous) => sequence.Measure(Measurement.Time(Composition.Duration, sequence.Now - previous));
        return this;
    }

    internal void Finish(string message, string? compact = null) => Do(_ => sequence.Complete(message, compact));

    // Either half may arrive first. Retain the timed observation until its partner arrives.
    internal Step<T> Together<TOther>(Signal<TOther> other, Prompt prompt, params Prompt[] prompts) {
        T held = default!;
        pair = value => {
            if (HasValue) return;
            sequence.CloseTiming();
            held = value;
            received = sequence.Attempt;
            if (partner == received) Accept(value);
        };
        sequence.On(other, _ => {
            if (!sequence.Ready(previous)) return;
            partner = sequence.Attempt;
            if (received == partner) Accept(held);
        }, prompt, prompts);
        return this;
    }

    internal void Receive(T value) {
        if (stage == Stage.Next && !sequence.Ready(previous)) return;
        if (condition != null && !condition(value)) return;
        if (pair != null) pair(value);
        else Accept(value);
    }

    private void Accept(T value) {
        var previousTime = sequence.Advance(stage, Mask);
        measure?.Invoke(value, previousTime);
        continuations?.Invoke(value);
        accepted?.Invoke(value);
        if (continuations != null && sequence.Running && sequence.Steps[^1] == this) sequence.Confirm();
    }
}
