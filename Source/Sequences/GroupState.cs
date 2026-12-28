using System;

namespace SpeedrunGym.Sequences;

/// <summary>
/// The first matching edge enters this wait. A group only needs one flag per
/// member, regardless of how many orders the player can perform it in.
/// </summary>
internal sealed class GroupState : State {
    private readonly State entry;
    private readonly bool[] seen;
    private Feedback.Correction?[]? hints;
    private int slot = -1;
    internal int Count { get; private set; }
    internal bool IsChord { get; }

    internal override State GroupEnd { get; }
    internal override int? Remaining => base.Remaining - Count;
    internal override State Destination => Count == seen.Length ? GroupEnd : this;

    internal GroupState(State entry, State end, TimeSpan timeout, int size, bool sameTick)
        : base(size + end.Remaining, timeout) {
        this.entry = entry;
        GroupEnd = end;
        IsChord = sameTick;
        Limit = entry.Limit;
        seen = new bool[size];
    }

    internal void Reset() {
        if (Count == 0) return;
        Array.Clear(seen, 0, seen.Length);
        Count = 0;
    }

    internal int NextMember() => ++slot;
    internal override bool Pending(int member) => member < 0 || !seen[member];

    internal void Arrive(int member) {
        if (Count > 0) Watch(false, member);
        seen[member] = true;
        Count++;
    }

    internal override void Add(object source, Transition edge) {
        var member = edge with { Slot = slot };
        base.Add(source, member);
        // At the start, an expiry has no attempt to close. Another branch may open there.
        if (edge.Target != entry) entry.Add(source, member);
    }

    internal override void Expect(Feedback.Correction correction) {
        if (slot < 0) {
            base.Expect(correction);
            return;
        }
        hints ??= new Feedback.Correction?[seen.Length];
        if (hints[slot] is { } existing && existing != correction)
            throw new InvalidOperationException("Give alternatives for one member the same correction.");
        hints[slot] = correction;
    }

    internal override Feedback.Correction? Missing {
        get {
            if (hints != null)
                for (int i = 0; i < seen.Length; i++)
                    if (!seen[i] && hints[i] is { } hint) return hint;
            return base.Missing;
        }
    }
}
