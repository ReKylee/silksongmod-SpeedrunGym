using System;
using Node = SpeedrunGym.Sequences.StateMachine.Node;
using Transition = SpeedrunGym.Sequences.StateMachine.Transition;

namespace SpeedrunGym.Sequences;

/// <summary>
/// One waiting state handles every input order. Each member accepts one action per attempt,
/// even when several alternative hooks can satisfy it.
/// </summary>
internal sealed class ActionGroup(Node end, int size, bool sameTick, TimeSpan timeout)
    : Node(size + end.Remaining, timeout) {
    private readonly bool[] seen = new bool[size];
    private Feedback.Correction?[]? missing;
    private int bindingSlot = -1;

    internal Node End => end;
    internal bool SameTick => sameTick;
    internal int Count { get; private set; }
    internal override int? Remaining => base.Remaining - Count;
    internal bool IsComplete => Count == seen.Length;

    // Group-wide boundaries bind before the first slot and stay active until the last input.
    internal bool HasCaptured(int slot) => slot >= 0 && seen[slot];

    internal override void Expect(Feedback.Correction correction) {
        if (bindingSlot < 0) return;
        missing ??= new Feedback.Correction?[size];
        SetHint(ref missing[bindingSlot], correction);
    }

    internal override Feedback.Correction? Missing {
        get {
            if (missing == null) return null;
            for (int slot = 0; slot < size; slot++)
                if (!seen[slot] && missing[slot] is { } correction) return correction;
            return null;
        }
    }

    // Alternatives such as Jump | WallJump fill the same slot.
    internal override void Add(object source, Transition edge) =>
        base.Add(source, edge with { Slot = bindingSlot });

    internal void Bind<T>(StateMachine machine, IPattern<T> member, Func<T, bool> accept) {
        if (member is Chord<T>) {
            member.Connect(machine, this, this, ActionTimeout, accept);
            return;
        }

        int slot = ++bindingSlot;
        member.SingleAction(machine, this, this, ActionTimeout, action => {
            // The first member arrives through the preceding node. Once inside the group,
            // stop measuring every alternative for a member as soon as it is filled.
            if (Count > 0) Watch(false, slot);
            seen[slot] = true;
            Count++;
            return accept(action);
        });
    }

    // A nested chord adds its inputs to the same waiting state as its parent.
    internal sealed record Chord<T> : Pattern<T> {
        internal Chord(int size, Action<StateMachine, ActionGroup, Func<T, bool>> bind)
            : base(size, (machine, start, end, timeout, accept) => {
                var group = start as ActionGroup ?? new ActionGroup(end, size, sameTick: true, timeout);
                bind(machine, group, accept);
                if (group != start) group.Attach(machine, start);
            }) { }
    }

    internal void Attach(StateMachine machine, Node start) {
        Limit = start.Limit;
        // The first input can take any edge. Later inputs revisit this same node.
        foreach (var (source, edge) in Outgoing)
            start.Add(source, edge);
        machine.Cleared += Reset;
    }

    private void Reset() {
        if (Count == 0) return;
        Array.Clear(seen, 0, seen.Length);
        Count = 0;
    }
}
