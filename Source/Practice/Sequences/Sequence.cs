using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Practice.Sequences;

internal sealed class Sequence : ISequence {
    private enum Participation { Off, Observing, Tracking }

    Sequence ISequence.Sequence => this;
    private readonly PracticeSession session;
    private readonly List<Step> steps = [];
    private readonly HashSet<Signal> signals = [];
    private readonly HashSet<Control> observedControls = [];
    private readonly int timeoutMs;
    private readonly Ability prerequisites;
    private Sequence? source;
    private List<Sequence>? branches;
    private int limit;
    private ActionTiming? timing;
    private ulong required, inherited, progress, completed;
    private Tick last, finished;
    private Participation participation;
    private bool Connected => participation != Participation.Off;

    internal Technique? Technique { get; }
    internal string Id { get; }
    internal string Label { get; }
    internal IReadOnlyList<Step> Steps => steps;
    private Ability Requires => steps.Count == 0 ? prerequisites : steps[^1].Requires;
    internal Ability Missing => Requires & ~session.Abilities;
    internal bool IsRoot => source == null;
    internal bool Running { get; private set; }
    internal string? Hint { get; private set; }
    internal Measurements Samples { get; private set; }
    internal bool Tracked => participation == Participation.Tracking;
    internal Tick Now => session.Now;
    internal Interval? Delay { get; private set; }
    internal bool Requested => timing?.Requested == true;
    internal int Attempt { get; private set; }
    internal ulong Matched => completed != 0 && Now.Within(finished, 500) &&
        (progress == 0 || Now.Frame == finished.Frame) ? completed : Current;

    private ulong Current => Running || source == null ? progress : source.Current & inherited;

    internal Sequence(PracticeSession session, Technique? technique, string id, string label, Ability requires, int timeoutMs) {
        this.session = session;
        this.timeoutMs = timeoutMs;
        Technique = technique;
        Id = technique == null ? "" : id.Length == 0 ? technique.Id : $"{technique.Id}/{id}";
        Label = label;
        prerequisites = requires;
    }

    internal void On<T>(Signal<T> signal, Action<T> handler) => Listen(signal, handler, continuation: false);

    internal void On<T>(Signal<T> signal, Action<T> handler, bool continuation) =>
        Listen(signal, handler, continuation);

    internal void On<T>(Signal<T> signal, Action<T> handler, Prompt prompt, params Prompt[] prompts) {
        AddControls(prompt, prompts);
        Listen(signal, handler, continuation: false);
    }

    private void Listen<T>(Signal<T> signal, Action<T> handler, bool continuation) {
        signals.Add(signal);
        signal.Listen(value => {
            if (Connected) handler(value);
        }, continuation);
    }

    internal void CancelOn<T>(Signal<T> signal) => On(signal, _ => CancelBranch());

    internal void CancelOn<T>(Signal<T> signal, Prompt prompt, params Prompt[] prompts) =>
        On(signal, _ => CancelBranch(), prompt, prompts);

    internal void CancelBranch() {
        Cancel();
        if (branches != null)
            foreach (var child in branches)
                if (child.Connected) child.CancelBranch();
    }

    internal void Connect(HashSet<Control> controls) {
        bool eligible = session.Enabled && Missing == Ability.None;
        bool scored = eligible && Technique?.Enabled == true;
        bool active = scored || eligible && session.Pin == this;
        if (branches != null) {
            foreach (var branch in branches) {
                branch.Connect(controls);
                active |= branch.Connected;
            }
        }

        var next = scored ? Participation.Tracking : active ? Participation.Observing : Participation.Off;
        if (next != participation) {
            int listeners = (active ? 1 : 0) - (Connected ? 1 : 0);
            int scorers = (scored ? 1 : 0) - (Tracked ? 1 : 0);
            foreach (var signal in signals) signal.Change(listeners, scorers);
            participation = next;
        }
        if (!active) return;
        foreach (var control in observedControls) controls.Add(control);
        foreach (var step in steps) Include(step.Prompts);

        void Include(Prompt[] prompts) {
            foreach (var prompt in prompts)
                if (prompt.Key != null) controls.Add(prompt.Key);
        }
    }

    private void AddControls(Prompt first, Prompt[] rest) {
        if (first.Key != null) observedControls.Add(first.Key);
        foreach (var prompt in rest)
            if (prompt.Key != null) observedControls.Add(prompt.Key);
    }

    internal Step<T> Start<T>(Signal<T> signal, params Prompt[] prompts) =>
        Listen(signal, prompts, Stage.Start, Ability.None);

    internal Step<T> Start<T>(Signal<T> signal, Ability requires, params Prompt[] prompts) =>
        Listen(signal, prompts, Stage.Start, requires);

    internal Step<T> From<T>(Step<T> prefix, params (Step Step, Prompt[] Prompts)[] cues) {
        var parent = prefix.Sequence;
        if (steps.Count != 0 || parent.session != session || parent == this)
            throw new InvalidOperationException("Continue from a step in the same session.");
        source = parent;
        (parent.branches ??= []).Add(this);
        // Only inherit the requirements and measurements up to the chosen step.
        inherited = prefix.Mask | (prefix.Mask - 1);
        foreach (var step in parent.steps) {
            if (Technique != null) step.Targets?.Invoke(Technique.Timing);
            if (step == prefix) break;
            var prompts = PromptsFor(step);
            steps.Add(prompts == step.Prompts ? step : new Step(prompts, steps.Count, step.Requires) { Targets = step.Targets });
        }
        var start = new Step<T>(this, Stage.Start, 0, PromptsFor(prefix), steps.Count, prerequisites | prefix.Requires) {
            Targets = prefix.Targets
        };
        steps.Add(start);
        required = start.Mask;
        prefix.Continue(value => {
            if (Connected) start.Receive(value);
        });
        return start;

        Prompt[] PromptsFor(Step step) {
            foreach (var cue in cues)
                if (cue.Step == step) return cue.Prompts;
            return step.Prompts;
        }
    }

    internal void Note(string text) => Add(new Step([Prompt.Note(text)], steps.Count, Requires));

    internal Step<T> Listen<T>(Signal<T> signal, Prompt[] prompts, Stage stage, Ability signalRequires) {
        var requires = Requires;
        if (stage != Stage.Optional) {
            requires |= signalRequires;
            foreach (var prompt in prompts)
                if (prompt.Key != null) requires |= prompt.Key.Requires;
        }
        var step = new Step<T>(this, stage, required, prompts, steps.Count, requires);
        Add(step);
        if (stage != Stage.Optional) required |= step.Mask;
        On(signal, step.Receive, stage == Stage.Next);
        return step;
    }

    private void Add(Step step) {
        if (steps.Count == 64) throw new InvalidOperationException($"Too many steps in {Id}.");
        steps.Add(step);
    }

    internal bool Has(Step step) => (progress & step.Mask) != 0;
    internal bool Ready(ulong previous) => Running && (progress & required) == previous;

    internal Tick Advance(Stage stage, ulong mask) {
        if (stage == Stage.Start) {
            if (Running) Cancel();
            completed = 0;
            Attempt++;
            if (source != null) {
                progress = source.progress & inherited;
                Samples = source.Samples;
            }
            Delay = source?.Delay;
            Running = true;
            limit = timeoutMs;
            if (limit > 0) session.WatchTimeout(this);
        }
        progress |= mask;
        var previous = last;
        if (stage != Stage.Optional) {
            CloseTiming();
            last = Now;
        }
        return previous;
    }

    internal void CloseTiming() {
        if (timing == null) return;
        Delay = timing.Delay(Now);
        timing.End();
        timing = null;
    }

    internal void Await(ActionTiming input) {
        Delay = null;
        timing = input;
        timing.Begin(Now);
    }

    internal void SetTimeout(int ms) {
        if (limit == 0) session.WatchTimeout(this);
        last = Now;
        limit = ms;
    }

    internal void Measure(Measurement? measure) {
        if (measure is { } sample) Samples = Samples.Append(sample);
    }

    internal void SetHint(string? hint) {
        Hint = hint;
        Technique?.SetHint(this, hint);
    }

    internal Action? TimedOut { get; set; }

    internal void Expire() {
        if (Now.Within(last, limit)) return;
        TimedOut?.Invoke();
        Cancel();
    }

    internal void Cancel() {
        if (Running && limit > 0) session.StopTimeout(this);
        timing?.End();
        timing = null;
        Running = false;
        Samples = default;
        progress = 0;
        SetHint(null);
    }

    internal void Reset() {
        Cancel();
        completed = 0;
    }

    internal void Resolve(Verdict? verdict) {
        if (verdict is Verdict.Missed or Verdict.Almost) Cancel();
        else Confirm();
    }

    internal void Confirm() {
        completed = progress;
        finished = Now;
        Cancel();
    }

    internal void Complete(string message, string? compact = null, bool merged = false) {
        var data = Samples;
        Confirm();
        Record(message, data, compact, merged);
    }

    internal void Record(string message, Measurements data, string? compact = null, bool merged = false) {
        if (!Tracked || Technique == null) return;
        var timing = Technique.Timing;
        var score = timing.Evaluate(data);
        var verdict = score.HasValue || !timing.HasTargets ? Verdict.Good : Verdict.Observed;
        if (score?.Outside is { } error) {
            verdict = Verdict.Almost;
            (message, compact) = timing.Correction(error);
        }
        Publish(verdict, message, data, compact, merged);
    }

    internal void Report(Verdict verdict, string message, Measurements? data = null, string? compact = null) {
        var values = data ?? Samples;
        Resolve(verdict);
        Publish(verdict, message, values, compact);
    }

    // Delayed evidence, such as a walljump peak, must not clear the next attempt.
    internal void Publish(Verdict verdict, string message, Measurements data, string? compact = null, bool merged = false) {
        if (!Tracked || Technique == null) return;
        var result = new Result(Technique, verdict, message, data, compact);
        Technique.History.Append(result);
        if (!merged) session.Publish(result);
    }
}
