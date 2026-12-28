using System;
using System.Collections.Generic;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

/// <summary>
/// The decision belongs to the event being processed. A rejected transition can
/// end an attempt silently or explain why the player could not complete it.
/// </summary>
internal readonly record struct Decision {
    internal bool Accepted { get; private init; }
    internal Feedback? Reason { get; private init; }

    internal static Decision Advance => new() { Accepted = true };
    internal static Decision Reject(Feedback? reason = null) => new() { Reason = reason };
}

/// <summary>
/// A wait between actions. Each source has exactly one outgoing edge in this state.
/// A transition back to the start ends the wait without capturing an action.
/// </summary>
internal class State(int? remaining, TimeSpan timeout = default) {
    internal sealed record Transition(State Target, Func<GameEvent, Decision> Evaluate, InputTiming? Timing,
        int Slot = -1, bool BeginsAttempt = false, Transition? Continuation = null);

    private readonly Dictionary<object, Transition> outgoing = [];
    internal virtual int? Remaining { get; } = remaining;
    internal virtual State Destination => this;
    internal virtual State? GroupEnd => null;
    internal virtual Feedback.Correction? Missing { get; private set; }
    internal Window? Limit { get; set; }

    internal double Deadline(double now) =>
        Math.Min(timeout.DeadlineAfter(now), Limit?.Deadline(this, now) ?? double.PositiveInfinity);

    internal virtual void Expect(Feedback.Correction correction) {
        if (Missing != null && Missing != correction)
            throw new InvalidOperationException("Give alternatives a shared correction until a branch is chosen.");
        Missing = correction;
    }

    internal virtual void Add(object source, Transition edge) {
        if (!outgoing.TryAdd(source, edge))
            throw new InvalidOperationException("Two transitions use the same action in one wait.");
    }

    /// <summary>
    /// Compile a new opening as an ordinary outgoing edge. An authored transition
    /// always owns its input, including when its guard rejects that input.
    /// </summary>
    internal void LinkOpenings(List<State> waits, State end) {
        foreach (var (source, first) in outgoing) {
            var fresh = first with { BeginsAttempt = true, Timing = null, Slot = -1 };
            foreach (var wait in waits) {
                if (wait.outgoing.TryAdd(source, fresh)) continue;
                // A final swing can also be the opening swing of the next combo.
                var edge = wait.outgoing[source];
                if (first.Target == end || first.Target.GroupEnd != null) continue;
                if (edge.Target == end || edge.Target.GroupEnd == end)
                    wait.outgoing[source] = edge with { Continuation = first };
            }
        }
    }

    internal Transition? On(object source) => outgoing.TryGetValue(source, out var edge) ? edge : null;
    internal virtual bool Pending(int slot) => true;

    internal void Watch(bool waiting, int? member = null) {
        foreach (var edge in outgoing.Values) {
            if (edge.Timing == null || member != null && member != edge.Slot) continue;
            if (Pending(edge.Slot)) edge.Timing.Watch(waiting);
        }
    }

    internal void BeginWindow(TimeSpan duration, TimeSpan firstWait) {
        if (outgoing.Count != 0 || GroupEnd != null)
            throw new InvalidOperationException("Set FinishWithin on the whole follow-up before choosing a branch.");
        // The join is created before we see the first action of a nested query.
        // Its explicit window can extend the default, but never an enclosing deadline.
        timeout = firstWait;
        Limit = new Window(this, duration, Limit);
    }

    /// <summary>
    /// A shared deadline for a whole phrase. The clock starts on entry to the first
    /// wait, so later actions cannot extend it by taking a different branch.
    /// </summary>
    internal sealed class Window(State first, TimeSpan duration, Window? outer) {
        private double deadline;

        internal double Deadline(State state, double now) {
            if (state == first)
                deadline = Math.Min(duration.DeadlineAfter(now), outer?.Deadline(state, now) ?? double.PositiveInfinity);
            return deadline;
        }
    }
}
