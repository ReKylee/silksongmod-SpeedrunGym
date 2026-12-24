using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique TransitionDash = new(
        "transition-dash", "Transition dash", Category.Movement, "Dashes", "prompt_swiftstep",
        Watch.Dash, order: 40,
        variations: [Line(Sprint, At(Mark.Gate, Cue("room edge")), ReleaseSprint, EndDash)],
        description: "Release Sprint as you leave through the side of a room. Press it again as the next room opens.",
        target: "Dash as soon as control returns.", timing: new(60, [Metric.Dash], dashCue: "Press Dash sooner as the room opens."), aliases: "Dash out of transitions",
        showDuringTransition: true,
        resources: [Video(26, 38)],
        compose: static (play, move) => {
            var jumps = play.Jumps;
            bool carriedSprint = false, carriedDash = false, enteredGround = false;
            var attempt = jumps.AfterEntry(move);
            jumps.Entered += (sprinting, dashing) => {
                if (!move.Active) return;
                attempt.Entering = true;
                carriedSprint = sprinting;
                carriedDash = dashing;
                enteredGround = false;
                if (sprinting) move.Confirm(Mark.Sprint);
                move.Confirm(Mark.Gate);
            };
            jumps.SprintSampled += sprint => {
                // A release during loading leaves the first playable sample up, without an edge.
                if (!attempt.Active || !(sprint.Released || carriedSprint && !sprint.Held)) return;
                carriedSprint = false;
                move.Confirm(Mark.ReleaseDash);
            };
            jumps.Dashed += (dash, _, groundDash) => {
                if (groundDash && attempt.Next.Active) Finish(dash.Time);
            };
            jumps.EntryUpdated += (now, grounded, dashing, sprinting, interrupted) => {
                if (!attempt.Next.Active) return;
                if (interrupted || enteredGround && !grounded || attempt.Next.Expired(now)) {
                    attempt.Reset();
                    return;
                }
                enteredGround = grounded;
                if (!dashing) carriedDash = false;
                else if (grounded && !carriedDash) {
                    Finish(now);
                    return;
                }
                if (attempt.Next.Delay(now) is not { Milliseconds: > 400 }) return;
                if (carriedSprint && sprinting)
                    move.Report(Verdict.Missed, "Release Sprint in the doorway, then dash.");
                attempt.Reset();
            };

            void Finish(Tick now) {
                var delay = attempt.Next.Delay(now);
                if (attempt.Next.Expired(now) || delay is { Milliseconds: > 400 }) attempt.Reset();
                else {
                    attempt.Next = default;
                    move.Complete("Dashed on entry", new(Measure.Time(Metric.Dash, delay)));
                }
            }
        });
}
