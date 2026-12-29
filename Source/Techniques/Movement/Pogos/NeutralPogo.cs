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

    private static readonly TimeSpan FollowUpWindow = TimeSpan.FromMilliseconds(350);

    // A bounce, dash or spear can start on either side of the floor callback.
    // Each leads into a different technique, even if Hornet briefly touched down.
    private static readonly Pattern<Game.GameEvent> OtherExit = PogoContact | Dash | SpearWindup;

    private static readonly Pattern<IReadOnlyList<Game.GameAction>> FollowUp = AnyOrder(
        (Jump | OtherExit).OfType<Game.Jump>() with {
            Missing = new Correction("No jump followed the landing.", BufferJump)
        },
        Control.Move.Pressed with {
            Missing = new Correction("No new movement input followed the landing.", "Press Left or Right again after landing.")
        }
    ) with {
        ExpiresOn = Landing,
        FinishWithin = FollowUpWindow,
        Prompts = [Control.Move.Resume],
        Missing = new Correction("No jump or new movement input followed the landing.",
            "Buffer Jump just before landing, then move again.")
    };

    internal static readonly Pattern<Match> Sequence = (
        from launch in Jump
        where !launch.Sprinting
        from dive in PogoDash.DiveFromJump
        from landing in Landing with {
            ExpiresOn = OtherExit,
            Prompts = [Control.Move.Release, Control.Jump.Buffer, .. Landing.Prompts],
            Feedback = Touchdown
        }
        from followUp in FollowUp
        select new Match(launch, dive, landing, followUp)
    ) with {
        Feedback = Describe
    };

    private static IReadOnlyList<Feedback> Touchdown(Game.Landing landing) {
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

        return report;
    }

    private static IReadOnlyList<Feedback> Describe(Match pogo) {
        var landing = pogo.Landing;
        var report = new List<Feedback>(2);
        foreach (var action in pogo.FollowUp) {
            if (action is Game.Jump jump)
                report.Add(Delay(landing, jump, "Jump delay", BufferJump, "Landing to jump"));
            if (landing.Neutral && action is Game.ButtonChange move)
                report.Add(Delay(landing, move, "Movement delay", "Move sooner after landing.", "Landing to movement"));
        }
        return report;
    }

    internal static readonly Technique Definition = new(
        "neutral-pogo", "Neutral pogo", TechniqueGroup.Pogos,
        [new(Sequence)],
        "Release Left and Right during the pogo. Land neutral, then move again and jump. You can buffer Jump and keep holding Down.",
        "End the pogo on landing and jump again immediately.") {
        Icon = "prompt_nail_art",
        Name = "Neutral Pogos",
        Aliases = "Pogo NILs Pogo lag canceling",
        AvailabilityWarning = PogoDash.DownspikeWarning,
        DefaultMarginMs = Pattern.DefaultMarginMs,
        DefaultLandingMarginMs = AlignmentMarginMs,
        Resources = [
            MovementGuide("neutral-pogos--pogo-nils--pogo-lag-canceling"),
            MovementClip("Neutral landing", "npogo.gif"),
            MovementClip("Pogo height", "ox-pogo-examples.mp4", "Ox"),
            Video(19, 21, "Jump buffer"),
        ]
    };
}
