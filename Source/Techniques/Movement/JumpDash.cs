using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique JumpDash = new(
        "jump-dash", "Jump dash", Category.Movement, "Dashes", "prompt_swiftstep",
        Watch.Jump | Watch.Dash, order: 20,
        variations: [Variant("sequential", "Sequential", Jump, EndDash, At(Mark.Landing, Cue("land"), Cue("repeat"))),
            Variant("together", "Together", Together(Mark.Finish, Press(Control.Jump), Press(Control.Dash)), At(Mark.Landing, Cue("land"), Cue("repeat")))],
        description: "Use a low air dash so landing refreshes the next dash.",
        target: "Jump and dash together, or dash on the first allowed update.",
        timing: new(60, [Metric.Dash]), name: "Jump dashing",
        resources: [
            MovementGuide("jump-dashing"),
            MovementClip("Low air dash", "jump-dashing.gif"),
        ],
        compose: static (play, move) => {
            var jumps = play.Jumps;
            int variant = 0;
            var attempt = jumps.AfterJump(move);
            jumps.Jumped += (now, dash, pressed) => {
                if (!move.Active) return;
                variant = pressed && dash.Pressed ? 1 : 0;
                attempt.Next.Begin(QueuedAction.Dash, now, dash, 1500);
                if (variant == 0) move.Confirm(Mark.Jump);
            };
            jumps.Dashed += (dash, claimed, _) => {
                if (!attempt.Next.Active) return;
                if (claimed) attempt.Reset();
                else if (!dash.Grounded && !attempt.Next.Expired(dash.Time)) {
                    var delay = attempt.Next.Delay(dash.Time);
                    attempt.Next = default;
                    move.Complete("Jump dash confirmed", new(Measure.Time(Metric.Dash, delay)), variant: variant);
                }
            };
            jumps.Landed += _ => Miss();
            jumps.AirborneUpdated += (now, _, _) => {
                if (attempt.Next.Expired(now)) Miss();
            };

            void Miss() {
                if (!attempt.Next.Active) return;
                if (attempt.Next.Requested) move.Report(Verdict.Missed, "Press Jump and Dash together.");
                attempt.Reset();
            }
        });
}
