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

    private static readonly TimeSpan ResumeWindow = TimeSpan.FromMilliseconds(1000);
    private static readonly TimeSpan GroundedResumeWindow = TimeSpan.FromMilliseconds(400);

    internal readonly record struct Match(Game.Jump Launch, Game.Slash Pogo, Game.Landing? Landing, Game.GameEvent Resume);

    internal static readonly Pattern<Game.Slash> DiveFromJump =
        Dive with { ExpiresOn = Landing };

    internal static readonly Pattern<Match> Sequence;

    static PogoDash() {
        // Holding Sprint can resume the run without a new HeroDash.
        var resume = (ForwardDash | Sprint) with {
            Missing = new Correction("Sprint did not resume.", "Repress Sprint as the pogo finishes.")
        };
        var airborne = resume.Select(action => (landing: (Game.Landing?)null, action));
        var grounded = (
            from landing in Landing
            from action in resume
            select (landing: (Game.Landing?)landing, action)
        ) with { Timeout = GroundedResumeWindow };

        Sequence = (
            from launch in SprintLaunch
            from pogo in DiveFromJump with {
                Prompts = [Control.Sprint.Release, .. Dive.Prompts]
            }
            from exit in (airborne | grounded) with {
                FinishWithin = ResumeWindow,
                Prompts = [Control.Sprint.Press]
            }
            select new Match(launch, pogo, exit.landing, exit.action)
        ) with {
            Feedback = Describe
        };

        Definition = new(
            "pogo-dash", "Pogo dash", TechniqueGroup.Pogos,
            [new(Sequence)],
            "Buffer each transition. Release Sprint only for the pogo.",
            "Start the pogo and next dash as soon as each becomes available.") {
            Icon = "prompt_nail_art",
            Name = "Pogo Dashing",
            Aliases = "Dive dashing Wave dashing",
            AvailabilityWarning = DownspikeWarning,
            DefaultMarginMs = Pattern.DefaultMarginMs,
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
