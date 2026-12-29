using System;
using R3;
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
    private static readonly Pattern<Game.Dash> Finish = ForwardAirDash with {
        Prompts = [],
        ExpiresOn = Landing
    };
    private static readonly Pattern<Game.Landing> FollowThrough = Landing with {
        Prompts = [.. Landing.Prompts, new(null, "repeat")]
    };

    internal static readonly Pattern<(Game.Jump Launch, Game.ButtonChange SprintPress, Game.Dash Dash)> Sequence =
        CreateSequence();

    /// <summary>
    /// A simultaneous press reports Sprint before the game confirms takeoff.
    /// A dash after takeoff reports Sprint after that confirmation. Both paths
    /// need a confirmed air dash, even when all three events share an input update.
    /// </summary>
    private static Pattern<(Game.Jump Launch, Game.ButtonChange SprintPress, Game.Dash Dash)> CreateSequence() {
        var afterJump = (
            from press in Control.Sprint.Pressed with { ExpiresOn = Landing }
            from dash in Finish with {
                Missing = new Correction("No air dash followed the press.", "Press Jump and Sprint together.")
            }
            select (press, dash)
        ) with { FinishWithin = Window };

        var sequential =
            from launch in Takeoff
            from input in afterJump
            select (launch, input.press, input.dash);

        // Only a complete chord can start a new attempt. A second Sprint press
        // by itself must not replace the press already waiting for an air dash.
        var chord = new Move<Game.ButtonChange>(Control.Jump.Presses
            .CombineLatest(Control.Sprint.Presses, (jump, sprint) => jump.InputTick == sprint.InputTick ? sprint : null)
            .WhereNotNull());
        var together =
            from press in chord
            from launch in Takeoff with { ExpiresOn = Control.Jump.Released | Landing }
            from dash in Finish with {
                Missing = new Correction("No air dash followed takeoff.", "Hold Sprint through takeoff.")
            }
            select (launch, press, dash);

        return (sequential | together) with {
            Timeout = Window,
            Feedback = move => Timing(move.launch, move.press, move.dash)
        };
    }

    private static Feedback[] Timing(Game.Jump jump, Game.ButtonChange press, Game.Dash dash) {
        if (dash.DelayAfter(jump) is { } delay)
            return [new Duration("Dash delay", delay, "Dash sooner.") { Frames = dash.DelayFramesAfter(jump) }];
        // A buffered launch can follow the shared button press by several ticks.
        return press.InputTick <= jump.InputTick
            ? [new Duration("Dash delay", TimeSpan.Zero, "Dash sooner.") { Frames = 0 }]
            : [new Duration("Takeoff to Sprint press", jump, press)];
    }

    internal static readonly Technique Definition = new(
        "jump-dash", "Jump dash", Category.Movement, "Dashes", "prompt_swiftstep",
        [new(Sequence, followThrough: FollowThrough)],
        "Use a low air dash so landing refreshes the next dash.",
        "Press Jump and Sprint together, or dash as soon as you leave the ground.") {
        Name = "Jump Dash",
        DefaultMarginMs = Pattern.DefaultMarginMs,
        Resources = [
            MovementGuide("jump-dashing"),
            MovementClip("Low air dash", "jump-dashing.gif"),
        ]
    };
}
