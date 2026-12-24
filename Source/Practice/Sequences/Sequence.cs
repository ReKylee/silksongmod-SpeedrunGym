using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Practice.Sequences;

internal sealed class Sequence : ISequence {
    Sequence ISequence.Route => this;
    private readonly PracticeSession session;
    private readonly List<Step> steps = [];
    private readonly HashSet<Signal> signals = [];
    private readonly HashSet<Control> controls = [];
    private readonly int timeoutMs;
    private Ability prerequisites;
    internal Technique? Entry { get; }
    private Sequence? source;
    private List<Sequence>? branches;
    private bool selected, requested;
    private int limit;
    private ActionTiming? timing;
    private ulong required, progress, completed;
    private Tick last, finished;
    private bool connected, tracking;
    private Measurements samples;

    internal string Id { get; }
    internal string Label { get; }
    internal string PinnedTitle { get; }
    internal IReadOnlyList<Step> Steps => steps;
    internal Ability Requires { get; private set; }
    internal Ability Missing => Requires & ~session.Abilities;
    internal bool Running { get; private set; }
    internal Measurements Samples => samples;
    internal bool Tracked => tracking;
    internal Tick Now => session.Now;
    internal Interval? Delay { get; private set; }
    internal bool Requested => timing?.Requested == true;
    internal Interval Elapsed { get; private set; }
    internal int Attempt { get; private set; }
    internal ulong Matched => completed != 0 && Now.Within(finished, 500) &&
        (progress == 0 || Now.Frame == finished.Frame) ? completed : Current;

    private ulong inherited;
    private ulong Current => Running || source == null ? progress : source.Current & inherited;

    internal Sequence(PracticeSession session, Technique? technique, string id, string label, Ability requires, int timeoutMs) {
        this.session = session;
        this.timeoutMs = timeoutMs;
        Entry = technique;
        Id = technique == null ? "" : id.Length == 0 ? technique.Id : $"{technique.Id}/{id}";
        Label = label;
        PinnedTitle = technique == null ? "" : label.Length == 0 ? technique.ShortName : $"{technique.ShortName} ({label})";
        Requires = prerequisites = requires;
    }

    internal void On<T>(Signal<T> signal, Action<T> handler, bool continuation = false) {
        if (signals.Add(signal)) Include(signal.Prompts);
        signal.Listen(value => {
            if (connected) handler(value);
        }, continuation);
    }

    internal void CancelOn<T>(Signal<T> signal) => On(signal, _ => CancelBranch());

    internal void CancelBranch() {
        Cancel();
        if (branches != null)
            foreach (var child in branches)
                if (child.connected) child.CancelBranch();
    }

    // Only selected leaves request their path. An ancestor is activated at most once.
    internal void Select() {
        if (Entry == null || Missing != Ability.None || !session.Enabled || !Entry.Enabled && session.Pin != this) return;
        selected = true;
        for (Sequence? node = this; node != null && !node.requested; node = node.source)
            node.requested = true;
    }

    internal void Connect(HashSet<Control> activeControls) {
        bool active = requested;
        requested = false;
        bool scored = selected && Entry?.Enabled == true;
        selected = false;
        if (connected != active || tracking != scored) {
            foreach (var signal in signals)
                signal.Change((active ? 1 : 0) - (connected ? 1 : 0), (scored ? 1 : 0) - (tracking ? 1 : 0));
            connected = active;
            tracking = scored;
        }
        if (active) activeControls.UnionWith(controls);
    }

    private void Include(Prompt[] prompts) {
        foreach (var prompt in prompts)
            if (prompt.Key != null) controls.Add(prompt.Key);
    }

    internal Step<T> Start<T>(Signal<T> signal, params Prompt[] prompts) => Listen(signal, prompts, Stage.Start);
    internal Step<T> From<T>(Step<T> prefix) {
        var parent = prefix.Route;
        if (steps.Count != 0 || parent.session != session || parent == this)
            throw new InvalidOperationException("Continue from a step in the same session.");
        source = parent;
        (parent.branches ??= []).Add(this);
        prerequisites |= parent.prerequisites;
        Requires |= prerequisites;
        foreach (var step in parent.steps) {
            Add(step);
            if (Entry != null) step.Targets?.Invoke(Entry.Timing);
            if (step == prefix) break;
        }
        var start = new Step<T>(this, Stage.Start, 0, [], steps.Count - 1);
        required = start.Mask;
        inherited = prefix.Mask | (prefix.Mask - 1);
        prefix.Continue(value => {
            if (connected) start.Receive(value);
        });
        return start;
    }

    internal void Note(string text) => Add(new Step([Prompt.Note(text)], steps.Count));

    internal Step<T> Listen<T>(Signal<T> signal, Prompt[] prompts, Stage stage) {
        if (prompts.Length == 0) prompts = signal.Prompts;
        var step = new Step<T>(this, stage, required, prompts, steps.Count, signal.Requires);
        Add(step);
        if (stage != Stage.Optional) required |= step.Mask;
        On(signal, step.Receive, stage == Stage.Next);
        return step;
    }

    private void Add(Step step) {
        if (steps.Count == 64) throw new InvalidOperationException($"Too many steps in {Id}.");
        Include(step.Prompts);
        if (step.Required) Requires |= step.Requires;
        steps.Add(step);
    }

    internal bool Has(Step step) => (progress & step.Mask) != 0;
    internal bool Ready(ulong previous) => Running && (progress & required) == previous;

    internal void Advance(Stage stage, ulong mask) {
        if (stage == Stage.Start) {
            if (Running) Cancel();
            Attempt++;
            if (source != null) {
                progress = source.progress & inherited;
                samples = source.samples;
            }
            Delay = source?.Delay;
            Running = true;
            limit = timeoutMs;
            if (limit > 0) session.WatchTimeout(this);
        }
        progress |= mask;
        if (stage == Stage.Optional) return;
        CloseTiming();
        Elapsed = Now - last;
        last = Now;
    }

    internal void CloseTiming() {
        if (timing == null) return;
        Delay = timing.Delay(Now);
        timing.End();
        timing = null;
    }

    internal void Await(ActionTiming input, int withinMs) {
        Delay = null;
        timing = input;
        timing.Begin(Now);
        if (withinMs > 0) SetTimeout(withinMs);
    }

    internal void SetTimeout(int ms) {
        if (limit == 0) session.WatchTimeout(this);
        last = Now;
        limit = ms;
    }

    internal void Measure(Measure? measure) {
        if (measure is { } sample) samples = samples.Append(sample);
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
        samples = default;
        progress = 0;
        if (Entry != null) Entry.Hint = null;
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
        var data = samples;
        Confirm();
        Record(message, data, compact, merged);
    }

    internal void Record(string message, Measurements data, string? compact = null, bool merged = false) {
        if (!tracking || Entry == null) return;
        var timing = Entry.Timing;
        var score = timing.Evaluate(data);
        var verdict = score.HasValue ? Verdict.Good : Verdict.Observed;
        if (score?.Outside is { } error) {
            verdict = Verdict.Almost;
            message = timing.Correction(error);
            compact = error.Metric == Metric.HeightAlignment ? message : Metrics.Label(error.Metric) + " late";
        }
        Publish(verdict, message, data, compact, merged);
    }

    internal void Report(Verdict verdict, string message, Measurements? data = null, string? compact = null) {
        var values = data ?? samples;
        Resolve(verdict);
        Publish(verdict, message, values, compact);
    }

    // Delayed evidence, such as a walljump peak, must not clear the next attempt.
    internal void Publish(Verdict verdict, string message, Measurements data, string? compact = null, bool merged = false) {
        if (!tracking || Entry == null) return;
        var result = new Result(Entry, verdict, message, data, compact);
        Entry.History.Append(result);
        if (!merged) session.Publish(result);
    }
}
