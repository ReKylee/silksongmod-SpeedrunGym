using System;
using SpeedrunGym.Attempts;
using SpeedrunGym.Events;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Practice.Sequences;

internal sealed partial class Sequence {
    private int limit;
    private ActionTiming? timing;
    private ulong required, inherited, progress, completed;
    private Tick last, finished;

    internal bool Running { get; private set; }
    internal string? Hint { get; private set; }
    internal Measurements Samples { get; private set; }
    internal Interval? Delay { get; private set; }
    internal int Attempt { get; private set; }
    internal bool Requested => timing?.Requested == true;
    internal Action? TimedOut { get; set; }

    internal ulong Matched => RecentlyCompleted ? completed : Current;

    private bool RecentlyCompleted =>
        completed != 0 && Now.Within(finished, 500) && (progress == 0 || Now.Frame == finished.Frame);

    private ulong Current => Running || source == null ? progress : source.Current & inherited;

    internal bool Has(Step step) => (progress & step.Mask) != 0;
    internal bool Ready(ulong previous) => Running && (progress & required) == previous;

    internal Tick Advance(Stage stage, ulong mask) {
        if (stage == Stage.Start) Begin();
        progress |= mask;
        var previous = last;
        if (stage != Stage.Optional) {
            CloseTiming();
            last = Now;
        }
        return previous;
    }

    private void Begin() {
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

    internal void Await(ActionTiming input) {
        Delay = null;
        timing = input;
        timing.Begin(Now);
    }

    internal void CloseTiming() {
        if (timing == null) return;
        Delay = timing.Delay(Now);
        EndTiming();
    }

    private void EndTiming() {
        timing?.End();
        timing = null;
    }

    internal void Measure(Measurement? measure) {
        if (measure is { } sample) Samples = Samples.Append(sample);
    }

    internal void SetHint(string? hint) {
        Hint = hint;
        Technique?.SetHint(this, hint);
    }

    internal void SetTimeout(int ms) {
        if (limit == 0) session.WatchTimeout(this);
        last = Now;
        limit = ms;
    }

    internal void Expire() {
        if (Now.Within(last, limit)) return;
        TimedOut?.Invoke();
        Cancel();
    }

    internal void Cancel() {
        if (Running && limit > 0) session.StopTimeout(this);
        EndTiming();
        Running = false;
        Samples = default;
        progress = 0;
        SetHint(null);
    }

    internal void CancelBranch() {
        Cancel();
        if (branches == null) return;
        foreach (var child in branches)
            if (child.Connected) child.CancelBranch();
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
}
