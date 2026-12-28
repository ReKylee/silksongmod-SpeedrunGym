using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Game;

namespace SpeedrunGym.Sequences;

/// <summary>
/// Endpoints and inherited settings for one occurrence of a pattern. Only the
/// compiler creates waits. A game action contributes one typed transition.
/// </summary>
internal readonly record struct Binding(StateMachine Machine, State From, State To,
    TimeSpan Timeout, TimeSpan Margin, List<State> Waits) {
    internal bool AtStart => From == Machine.Start;
    internal bool Whole => AtStart && To == Machine.End;
    internal bool Graded => Machine.Graded && To != Machine.Start;

    internal State Wait(int? length, TimeSpan timeout) {
        var state = new State(length + To.Remaining, timeout) { Limit = From.Limit };
        Waits.Add(state);
        return state;
    }

    internal Binding EnterGroup(int size, bool sameTick, Feedback.Correction? missing) {
        var group = new GroupState(From, To, Timeout, size, sameTick);
        if (Graded && missing != null) group.Expect(missing);
        Machine.Cleared += group.Reset;
        Waits.Add(group);
        return this with { From = group, To = group };
    }

    internal void Listen<T>(Observable<T> events, Func<T, Decision> accept, InputTiming? timing) where T : GameEvent {
        var readiness = AtStart || To == Machine.Start ? null : timing;
        From.Add(events, new State.Transition(To, action => accept((T)action), readiness));
        Machine.Observe(events);
    }
}
