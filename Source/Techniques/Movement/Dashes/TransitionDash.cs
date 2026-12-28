using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Game.GameTime;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class TransitionDash {
    private static readonly TimeSpan EntryWindow = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan DashWindow = TimeSpan.FromMilliseconds(400);

    internal static readonly Pattern<(Game.RoomEntry Entry, Game.Dash Dash)> Sequence = (
        from controlReturned in RoomEntry
        from dash in ForwardDash
        where !dash.Airborne && dash.Time <= EntryWindow.DeadlineAfter(controlReturned.EnteredAt)
        where (dash.DelayAfter(controlReturned) ?? dash.ElapsedSince(controlReturned)) <= DashWindow
        select (controlReturned, dash)
    ) with {
        Timeout = EntryWindow,
        Feedback = move => [Delay(move.controlReturned, move.dash, "Dash delay on entry",
            "Press Dash sooner as the room opens.", "Time from regaining control to starting the dash")]
    };

    internal static readonly Technique Definition = new(
        "transition-dash", "Transition dash", Category.Movement, "Dashes", "prompt_swiftstep",
        [new(Sequence)],
        "Release Sprint as you leave through the side of a room. Press it again as the next room opens.",
        "Dash as soon as control returns.") {
        Aliases = "Dash out of transitions",
        Rooms = RoomScope.OnEntry,
        DefaultMarginMs = 60f,
        Resources = [Video(26, 38)]
    };
}
