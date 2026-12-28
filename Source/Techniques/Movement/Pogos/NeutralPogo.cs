using System;
using System.Collections.Generic;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Sequences.Pattern;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class NeutralPogo {
    internal readonly record struct Match(Game.Jump Launch, Game.Slash Dive, Game.Landing Landing,
        IReadOnlyList<Game.GameAction> FollowUp);

    private const float AlignmentMarginMs = 40;
    private const string BufferJump = "Buffer Jump just before landing.";

    private static readonly Pattern<IReadOnlyList<Game.GameAction>> FollowUp = AnyOrder([
        Jump with {
            Missing = new Correction("No jump followed the landing.", BufferJump)
        },
        Control.Move.Pressed with {
            Missing = new Correction("No new movement input followed the landing.", "Press Left or Right again after landing.")
        }
    ], until: [Landing, Dash]) with {
        FinishWithin = TimeSpan.FromMilliseconds(350),
        Prompts = [Control.Move.Resume],
        Missing = new Correction("No jump or new movement input followed the landing.",
            "Buffer Jump just before landing, then move again.")
    };

    internal static readonly Pattern<Match> Sequence = (
        from launch in Jump
        where !launch.Sprinting
        from dive in PogoDash.DiveFromJump
        from landing in Landing.Before(PogoContact, Dash, FlightInterrupted) with {
            Prompts = [Control.Move.Release, Control.Jump.Buffer, .. Landing.Prompts],
            Feedback = Touchdown
        }
        from followUp in FollowUp
        select new Match(launch, dive, landing, followUp)
    ).RepeatFrom(Jump) with {
        Timeout = TimeSpan.FromMilliseconds(1500),
        Feedback = Describe
    };

    private static Feedback[] Touchdown(Game.Landing landing) {
        var report = new List<Feedback>(2);
        if (!landing.Neutral)
            report.Add(new Correction("You were moving sideways at landing.",
                "Release Left and Right until you touch down. You can keep holding Down."));

        if (landing.Alignment is { } offset)
            report.Add(new Duration("Landing alignment", offset,
                offset < TimeSpan.Zero ? "Start the pogo higher." : "Start the pogo lower.") {
                Landing = true,
                Target = TimeSpan.FromMilliseconds(AlignmentMarginMs),
                Problem = offset < TimeSpan.Zero ? "You landed before the pogo ended." : "The pogo ended above the floor."
            });

        return report.ToArray();
    }

    private static Feedback[] Describe(Match pogo) {
        var landing = pogo.Landing;
        var report = new List<Feedback>(2);
        foreach (var action in pogo.FollowUp) {
            if (action is Game.Jump jump)
                report.Add(Delay(landing, jump, "Jump delay", BufferJump, "Landing to jump"));
            if (landing.Neutral && action is Game.ButtonChange move)
                report.Add(Delay(landing, move, "Movement delay", "Move sooner after landing.", "Landing to movement"));
        }
        return report.ToArray();
    }

    internal static readonly Technique Definition = new(
        "neutral-pogo", "Neutral pogo", Category.Movement, "Pogos", "prompt_nail_art",
        [new(Sequence)],
        "Buffer Jump just before landing. Release Left and Right until you touch down to skip the stun. You can keep holding Down.",
        "End the pogo on landing and jump again immediately.") {
        Name = "Neutral Pogos",
        Aliases = "Pogo NILs Pogo lag canceling",
        AvailabilityWarning = PogoDash.DownspikeWarning,
        DefaultMarginMs = 60f,
        DefaultLandingMarginMs = AlignmentMarginMs,
        Resources = [
            MovementGuide("neutral-pogos--pogo-nils--pogo-lag-canceling"),
            MovementClip("Neutral landing", "npogo.gif"),
            MovementClip("Pogo height", "ox-pogo-examples.mp4", "Ox"),
            Video(19, 21, "Jump buffer"),
        ]
    };
}
