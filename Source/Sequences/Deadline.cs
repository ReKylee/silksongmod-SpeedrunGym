using System;
using System.Collections.Generic;

namespace SpeedrunGym.Sequences;

/// <summary>
/// One alarm per active attempt. The plugin advances the queue in game time,
/// so pausing the game also pauses pending waits. Equality is still on time.
/// </summary>
internal sealed class Deadline {
    private static readonly SortedList<Deadline, Action> queue = new(Comparer<Deadline>.Create((a, b) =>
        a.due == b.due ? a.id.CompareTo(b.id) : a.due.CompareTo(b.due)));
    private static int nextId;
    private readonly int id = nextId++;
    private double due = double.PositiveInfinity;

    internal static bool Pending => queue.Count > 0;

    internal static void Tick(double now) {
        while (Pending && queue.Keys[0].due < now) queue.Values[0]();
    }

    internal bool Passed(double now) => now > due;

    internal void Schedule(double time, Action expire) {
        // The deadline is its own sort key. Always remove it before changing its time.
        Clear();
        due = time;
        queue.Add(this, expire);
    }

    internal void Clear() {
        if (double.IsPositiveInfinity(due)) return;
        queue.Remove(this);
        due = double.PositiveInfinity;
    }
}
