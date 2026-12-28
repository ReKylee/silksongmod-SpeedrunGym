using System;
using System.Collections.Generic;
using System.Linq;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

/// <summary>
/// Both group operators bind their members to the same wait. A chord returns a
/// typed tuple in declaration order. AnyOrder preserves the order of the events.
/// </summary>
internal static class GroupPatterns {
    private static void Member<T>(Binding path, IPattern<T> input, Func<T, Decision> accept) {
        if (input is Pattern<T> { Order: ActionOrder.Together }) {
            input.Connect(path, accept);
            return;
        }
        if (input.Length != 1) throw new InvalidOperationException("Expected a single action.");
        var group = (GroupState)path.From;
        int index = group.NextMember();
        input.Connect(path, value => {
            group.Arrive(index);
            return accept(value);
        });
    }

    internal static Pattern<IReadOnlyList<GameAction>> AnyOrder(IPattern<GameAction>[] actions) =>
        new(actions.Length, (path, accept) => {
            var group = (GroupState)path.From;
            var order = new GameAction[actions.Length];
            Decision Arrived(GameAction action) {
                order[group.Count - 1] = action;
                if (group.Count < order.Length) return Decision.Advance;
                var completed = order;
                order = new GameAction[actions.Length];
                return accept(completed);
            }
            foreach (var member in actions) Member(path, member, Arrived);
            path.Machine.Cleared += () => Array.Clear(order, 0, order.Length);
        }, ActionOrder.Any) { Prompts = actions.SelectMany(member => member.Prompts).Select(p => p with { Position = actions.Length }) };

    private static int ChordSize<T>(Pattern<T> action) => action switch {
        Pattern<T> { Order: ActionOrder.Together, Length: int size } => size,
        IPattern<GameAction> { Length: 1 } => 1,
        _ => throw new ArgumentException("Only player actions can form a chord.", nameof(action))
    };

    internal static Pattern<(TLeft Left, TRight Right)> Together<TLeft, TRight>(Pattern<TLeft> left, Pattern<TRight> right) {
        int size = ChordSize(left) + ChordSize(right);
        return new Pattern<(TLeft, TRight)>(size, (path, accept) => {
            (TLeft Left, TRight Right) pair = default;
            bool haveOne = false;

            Decision Arrived() {
                if (haveOne) return accept(pair);
                haveOne = true;
                return Decision.Advance;
            }

            Member(path, left, value => {
                pair.Left = value;
                return Arrived();
            });
            Member(path, right, value => {
                pair.Right = value;
                return Arrived();
            });
            path.Machine.Cleared += () => {
                pair = default;
                haveOne = false;
            };
        }, ActionOrder.Together) {
            Prompts = left.Prompts.Concat(right.Prompts.Select(p => p with { Together = true }))
                .Select(p => p with { Position = size })
        };
    }
}
