using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class JumpDash {
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(400);
    private static readonly Pattern<Game.Jump> Takeoff = Jump.Where(jump => !jump.Sprinting);
    private static readonly Pattern<Game.Dash> Finish = ForwardAirDash.Before(Landing, Control.Sprint.Pressed)
        .Until(FlightInterrupted) with { Prompts = [] };
    private static readonly Pattern<Game.Landing> FollowThrough = Landing with {
        Prompts = [.. Landing.Prompts, new(null, "repeat")]
    };

    private static readonly Pattern<(Game.ButtonChange Press, Game.Dash Dash)> AirDashInput = (
        from press in Control.Sprint.Pressed.Before(Dash, Landing, FlightInterrupted)
        from dash in Finish with {
            Missing = new Correction("No air dash followed the press.", "Press Jump and Sprint together.")
        }
        select (press, dash)
    ) with { FinishWithin = Window };

    internal static readonly Pattern<(Game.Jump Launch, Game.ButtonChange SprintPress, Game.Dash Dash)> AirInput = (
        from launch in Takeoff
        from input in AirDashInput
        select (launch, input.Press, input.Dash)
    ) with {
        Feedback = move => Timing(move.launch, move.Press, move.Dash)
    };

    // The buttons share a tick. HeroJump starts a cooldown, so the dash comes later.
    private static readonly Pattern<(Game.ButtonChange Jump, Game.ButtonChange Sprint)> Buttons =
        Control.Jump.Pressed + Control.Sprint.Pressed;

    internal static readonly Pattern<(Game.ButtonChange JumpPress, Game.ButtonChange SprintPress,
        Game.Jump Launch, Game.Dash Dash)> TakeoffInput = (
        from buttons in Buttons
        from launch in Takeoff.Before(Dash, Landing, Relaunch, Control.Jump.Pressed) with { Prompts = [] }
        from dash in Finish with {
            Missing = new Correction("No air dash followed takeoff.", "Hold Sprint through takeoff.")
        }
        select (buttons.Jump, buttons.Sprint, launch, dash)
    ) with {
        Timeout = Window,
        Feedback = move => Timing(move.launch, move.Sprint, move.dash)
    };

    private static Feedback[] Timing(Game.Jump jump, Game.ButtonChange press, Game.Dash dash) {
        // A buffered launch can follow the shared button press by several ticks.
        if (press.InputTick <= jump.InputTick) return [new Duration("Dash delay", TimeSpan.Zero, "Dash sooner.") { Frames = 0 }];

        return dash.DelayAfter(jump) is { } delay
            ? [new Duration("Dash delay", delay, "Dash sooner.") { Frames = dash.DelayFramesAfter(jump) }]
            : [new Duration("Takeoff to Sprint press", jump, press)];
    }

    internal static readonly Technique Definition = new(
        "jump-dash", "Jump dash", Category.Movement, "Dashes", "prompt_swiftstep",
        [new(AirInput, "Sequential", FollowThrough), new(TakeoffInput, "Together", FollowThrough)],
        "Use a low air dash so landing refreshes the next dash.",
        "Press Jump and Sprint together, or dash as soon as you leave the ground.") {
        Name = "Jump dashing",
        DefaultMarginMs = 60f,
        Resources = [
            MovementGuide("jump-dashing"),
            MovementClip("Low air dash", "jump-dashing.gif"),
        ]
    };
}
