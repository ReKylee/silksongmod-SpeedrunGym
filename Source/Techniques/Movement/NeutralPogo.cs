using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique NeutralPogo = new(
        "neutral-pogo", "Neutral pogo", Category.Movement, "Pogos", "prompt_nail_art",
        Watch.Move, order: 10,
        variations: [Line(Jump, Pogo, At(Mark.ReleaseMove, Release(Control.Move)),
            At(Mark.Buffer, Buffer(Control.Jump)), At(Mark.Landing, Cue("land")), At(Mark.Finish, Press(Control.Move)))],
        description: "Buffer Jump just before landing. Release Left and Right until you touch down to skip the stun. You can keep holding Down.",
        target: "End the pogo on landing and jump again immediately.",
        timing: new(60, [Metric.Direction, Metric.Jump], landingMs: 40), name: "Neutral Pogos",
        aliases: "Pogo NILs Pogo lag canceling",
        requires: Requirement.Downspike,
        resources: [
            MovementGuide("neutral-pogos--pogo-nils--pogo-lag-canceling"),
            MovementClip("Neutral landing", "npogo.gif"),
            MovementClip("Pogo height", "ox-pogo-examples.mp4", "Ox"),
            Video(19, 21, "Jump buffer"),
        ],
        compose: static (play, move) => {
            var landing = play.Jumps.Neutral;
            landing.Watch(move);
            landing.Jumped += () => move.Confirm(Mark.Jump);
            landing.Started += () => move.Confirm(Mark.DownAttack);
            landing.Centered += () => move.Confirm(Mark.ReleaseMove);
            landing.Buffered += () => move.Confirm(Mark.Buffer);
            landing.Landed += () => move.Confirm(Mark.Landing);
            landing.Cancelled += move.Cancel;
            landing.LostNeutral += early => move.Report(Verdict.Missed, early.HasValue
                ? "Wait for the landing before moving." : "Release movement before landing.",
                new(Measure.Time(Metric.Direction, early)));
            landing.Settled += (alignment, direction, jump, moved, launched) => {
                var data = new Measurements(alignment is { } ms ? new Measure(Metric.HeightAlignment, ms) : null,
                    Measure.Time(Metric.Direction, direction), Measure.Time(Metric.Jump, jump));
                if (moved && launched) move.Complete("Pogo landing and follow-up confirmed", data);
                else move.Report(Verdict.Almost, moved
                    ? "Buffer Jump just before landing." : "Move again after landing.", data);
            };
        });
}
