using System;
using System.Collections.Generic;

namespace SpeedrunGym.Sequences;

/// <summary>
/// Each training session advances its own deadlines. Ties expire in
/// machine creation order. An action exactly on its deadline is still on time.
/// </summary>
internal sealed class DeadlineQueue {
    private readonly SortedList<(double Due, int Order), Action> queue = [];
    private int nextOrder;

    internal bool Pending => queue.Count > 0;

    internal void Tick(double now) {
        while (Pending && queue.Keys[0].Due < now) queue.Values[0]();
    }

    internal sealed class Deadline(DeadlineQueue owner) {
        private (double Due, int Order) key = (double.PositiveInfinity, owner.nextOrder++);

        internal bool Passed(double now) => now > key.Due;

        internal void Schedule(double time, Action expire) {
            Clear();
            key.Due = time;
            owner.queue.Add(key, expire);
        }

        internal void Clear() {
            if (double.IsPositiveInfinity(key.Due)) return;
            owner.queue.Remove(key);
            key.Due = double.PositiveInfinity;
        }
    }
}
