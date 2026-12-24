using System.Collections.Generic;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Attempts;

// A step can require several accepted actions in either order. Only the current
// step sees an action, even when the next step uses the same button.
internal readonly struct Step(Mark actions, Mark checkpoint, Metric? clock = null) {
    internal Mark Actions { get; } = actions;
    internal Mark Checkpoint { get; } = checkpoint;
    internal Metric? Clock { get; } = clock;
}

internal sealed class ActionChain(TechniqueState move, double timeoutMs, Step[] steps) {
    private Tick? last;
    private int index;
    private Mark received;
    private Measurements times;

    internal TechniqueState Move => move;
    internal bool Active => last.HasValue;
    internal Interval? Elapsed(Tick now) => now - last;
    internal bool Complete => Active && index == steps.Length;
    internal Mark Remaining => index == steps.Length ? Mark.None : steps[index].Actions & ~received;
    internal bool Partial => received != Mark.None;
    internal Measurements Times => times;
    internal bool InWindow(Interval elapsed) => Interval.WithinMargin(elapsed.Milliseconds, timeoutMs);
    internal bool Expired(Tick now) => Active && !now.Within(last, timeoutMs);

    internal void Begin(Tick now, Mark startAt = Mark.None) {
        last = now;
        index = 0;
        received = Mark.None;
        times = default;
        if (startAt == Mark.None) return;
        move.Cancel();
        while (!Complete && (Remaining & startAt) == 0) ++index;
        if (!Accept(startAt, now)) Reset();
    }

    internal bool Accept(Mark action, Tick now, Interval? delay = null) {
        if (!Active || Expired(now) || (Remaining & action) == 0) return false;
        var step = steps[index];
        last = now;
        received |= action;
        if (step.Clock is { } clock && delay is { } elapsed)
            times = times.Append(new Measure(clock, elapsed.Milliseconds, elapsed.Frames));
        if (Remaining != Mark.None) return true;
        move.Confirm(step.Checkpoint);
        ++index;
        received = Mark.None;
        return true;
    }

    internal void Reset() {
        if (Active) move.Cancel();
        last = null;
        index = 0;
        received = Mark.None;
        times = default;
    }
}

internal sealed class ChainGroup {
    private readonly List<ActionChain> chains = [];

    internal bool Enabled => chains.Exists(static c => c.Move.Active);
    internal bool Tracked => chains.Exists(static c => c.Move.Tracked);
    internal bool Pinned => chains.Exists(static c => c.Move.Pinned);

    internal void Add(ActionChain chain) => chains.Add(chain);

    internal void Expire(Tick now) {
        foreach (var chain in chains)
            if (chain.Expired(now)) chain.Reset();
    }

    internal void Reset() {
        foreach (var chain in chains) chain.Reset();
    }
}
