using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal readonly struct SpearCast(bool neutral, bool clear, bool buffered, Interval? delay) {
    internal int Variant { get; } = neutral ? 0 : 1;
    internal bool Clear { get; } = clear;
    internal bool Buffered { get; } = buffered;
    internal Interval? Delay { get; } = delay;
}

// Both attacks measure from their own first cast opportunity, even on a miss or block.
internal sealed class SpearAttack {
    private ActionWindow cast;
    private bool buffered, queueExpired;
    private SpearCast? captured;
    private readonly List<(TechniqueState Move, Metric Timing, Action Began, Predicate<SpearCast> Direction)> routes = [];

    internal bool Enabled => routes.Exists(static route => route.Move.Active);
    internal bool Tracked => routes.Exists(static route => route.Move.Tracked);
    internal Watch Waiting => cast.Waiting;

    internal void Follow(TechniqueState move, Metric timing, Action onAttack, Predicate<SpearCast> direction) =>
        routes.Add((move, timing, onAttack, direction));

    internal void Begin(Tick now) {
        if (!Enabled) return;
        foreach (var route in routes)
            if (route.Move.Active) route.Began();
        cast.Begin(QueuedAction.QuickCast, now);
    }

    internal void Observe(Tick now, ActionSample sample, bool selected, bool pastQueueLimit) {
        cast.Observe(new(now, QueuedAction.QuickCast, sample));
        if (sample.Pressed) queueExpired = false;
        else if (buffered && pastQueueLimit) queueExpired = true;
        buffered = selected && sample.Queued && !sample.Available;
    }

    internal void Capture(Tick now, ActionSample input, bool neutral, bool clear) {
        cast.Observe(new(now, QueuedAction.QuickCast, input));
        captured = new(neutral, clear, input.Queued, cast.Delay(now));
    }

    internal SpearCast? Start() {
        var result = captured;
        Clear();
        if (result is not { } value) return null;
        foreach (var (move, _, _, direction) in routes) {
            if (!move.Pinned) continue;
            if (direction(value)) move.Confirm(Mark.Direction, value.Variant);
            move.Confirm(Mark.Cast, value.Variant);
        }
        return result;
    }

    internal void Release(SpearCast? input) {
        foreach (var (move, timing, _, _) in routes) {
            if (!move.Active) continue;
            if (input is not { } value) {
                move.Report(Verdict.Observed, "Spear released");
                move.Cancel();
                continue;
            }
            string text = value.Variant == 0 ? "Low spear" : "Rising spear";
            if (value.Buffered) text += " buffered";
            move.Complete(text, new(Measure.Time(timing, value.Delay),
                new Measure(Metric.CastDirection, value.Variant)), variant: value.Variant);
        }
    }

    internal void Expire(Tick now) {
        if (!queueExpired || captured.HasValue || !cast.Delay(now).HasValue) return;
        foreach (var route in routes)
            route.Move.Report(Verdict.Missed, "Cast later. The buffer expired.", compact: "Cast later");
    }

    internal void Miss() {
        foreach (var route in routes)
            route.Move.Report(Verdict.Missed, "Let the spear release before cancelling.");
    }

    private void Clear() {
        cast = default;
        buffered = queueExpired = false;
        captured = null;
    }

    internal void Cancel() {
        Clear();
        foreach (var route in routes) route.Move.Cancel();
    }
}
