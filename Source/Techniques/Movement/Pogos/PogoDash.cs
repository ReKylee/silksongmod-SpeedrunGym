using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class PogoDash {
    internal const string DashDelay = "Dash delay";
    internal const string ResumeAdvice = "Repress Sprint as the pogo ends.";

    internal readonly record struct Match(Game.Jump Launch, Game.Slash Pogo, Game.Landing? Landing, Game.GameEvent Resume);

    internal static readonly Pattern<Game.Slash> DiveFromJump =
        Dive.Before(Landing, Dash, Relaunch, SprintAttack, Casts, Float, Bind);

    internal static readonly Pattern<Match> Sequence;

    static PogoDash() {
        // Holding Sprint can resume the run without a new HeroDash.
        var resume = (ForwardDash | Sprint).Until(FlightInterrupted) with {
            Missing = new Correction("Sprint did not resume.", "Repress Sprint as the pogo finishes.")
        };
        var airborne = resume.Select(action => (landing: (Game.Landing?)null, action));
        var grounded = (
            from landing in Landing
            from action in resume
            select (landing: (Game.Landing?)landing, action)
        ) with { Timeout = TimeSpan.FromMilliseconds(400) };

        var followUp = (
            from pogo in DiveFromJump with {
                Prompts = [Control.Sprint.Release, .. Dive.Prompts]
            }
            from exit in (airborne | grounded) with { Prompts = [Control.Sprint.Press] }
            select (pogo, exit.landing, exit.action)
        ) with { FinishWithin = TimeSpan.FromMilliseconds(1500) };

        Sequence = (
            from launch in SprintLaunch
            from move in followUp
            select new Match(launch, move.pogo, move.landing, move.action)
        ) with {
            Feedback = Describe
        };

        Definition = new(
            "pogo-dash", "Pogo dash", Category.Movement, "Pogos", "prompt_nail_art",
            [new(Sequence)],
            "Buffer each transition. Release Sprint only for the pogo.",
            "Start the pogo and next dash as soon as each becomes available.") {
            Name = "Pogo Dashing",
            Aliases = "Dive dashing Wave dashing",
            AvailabilityWarning = DownspikeWarning,
            DefaultMarginMs = 60f,
            Resources = [
                MovementGuide("pogo-dashing--dive-dashing--wave-dashing"),
                MovementClip("Pogo dash chain", "pogo-dashing.gif"),
                MovementClip("Sprint release", "pogo-dashing-slow.gif", "Slow motion"),
                Video(20, 33),
            ]
        };
    }

    internal static string? DownspikeWarning() => Game.Availability.HasDownspike == false
        ? "Equip a crest with a downspike to practice this pogo."
        : null;

    private static Feedback[] Describe(Match move) {
        bool sprinting = move.Resume is Game.Sprint;
        return [
            Delay(move.Launch, move.Pogo, "Pogo delay", "Press Down and Attack sooner.", "Jump to pogo"),
            Delay(move.Pogo, move.Resume, sprinting ? "Sprint delay" : DashDelay,
                ResumeAdvice, sprinting ? "Pogo to sprint" : "Pogo to dash")
        ];
    }

    internal static readonly Technique Definition;
}
