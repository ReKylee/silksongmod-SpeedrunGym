using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class DashNailDash {
    internal static readonly TimeSpan AfterCancel = TimeSpan.FromMilliseconds(400);

    // SprintAttack includes the opening dash. A hit can lift the hero before the cancel.
    private static Pattern<(Game.SprintAttack Attack, Game.Dash Cancel)> CancelWith(Pattern<Game.Dash> dash) =>
        from attack in SprintAttack
        from cancel in dash with {
            ExpiresOn = Jump | Slash,
            FinishWithin = Game.SprintAttack.RecoveryWindow
        }
        select (attack, cancel);

    internal static readonly Pattern<(Game.SprintAttack Attack, Game.Dash Cancel)> Sequence =
        CancelWith(ForwardDash with {
            Prompts = [Control.Sprint.Release, new(null, "brief pause"), .. Dash.Prompts]
        }) with {
            Feedback = move => [Delay(move.Attack, move.Cancel, "Dash delay",
                "Release and repress Sprint sooner.", "Sprint attack to dash")]
        };

    // In a longer combo the player taps Sprint to cancel the attack.
    internal static readonly Pattern<(Game.SprintAttack Attack, Game.Dash Cancel)> Opening =
        CancelWith(ForwardDash with { Prompts = Control.Sprint.ReleaseAndTap })
            .Where(move => move.Cancel.RespondedWithin(AfterCancel, after: move.Attack));

    internal static readonly Technique Definition = new(
        "dash-attack-dash", "Dash attack dashing", Category.Movement, "Dashes", "prompt_swiftstep",
        [new(Sequence)],
        "Release Sprint during the attack so you can dash again as it ends.",
        "Dash as soon as the attack ends.") {
        Name = "Dash Attack Dashing",
        DefaultMarginMs = Pattern.DefaultMarginMs,
        Resources = [
            MovementGuide("dash-attack-dashing"),
            MovementClip("Sprint repress", "dash-attack-dashing.gif"),
        ]
    };
}
