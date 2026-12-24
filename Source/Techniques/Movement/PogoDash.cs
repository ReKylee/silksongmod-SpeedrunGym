using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique PogoDash = new(
        "pogo-dash", "Pogo dash", Category.Movement, "Pogos", "prompt_nail_art",
        Watch.Dash | Watch.Attack, order: 30,
        variations: [Line(Sprint, Jump, ReleaseSprint, Pogo.On(Mark.DownAttack, Metric.Pogo), EndDash.On(Mark.Dash, Metric.Dash))],
        description: "Buffer each transition. Release Sprint only for the pogo.",
        target: "Start the pogo and next dash as soon as each becomes available.",
        timing: new(60, dashCue: "Repress Sprint as the pogo ends."),
        name: "Pogo Dashing", aliases: "Dive dashing Wave dashing",
        requires: Requirement.Downspike, enabledByDefault: true,
        resources: [
            MovementGuide("pogo-dashing--dive-dashing--wave-dashing"),
            MovementClip("Pogo dash chain", "pogo-dashing.gif"),
            MovementClip("Sprint release", "pogo-dashing-slow.gif", "Slow motion"),
            Video(20, 33),
        ],
        compose: static (play, move) => {
            var jumps = play.Jumps;
            var chain = move.Chain(1500);
            Tick? landed = null;
            bool wasSprinting = false;
            var attempt = jumps.AfterSprint(move);
            jumps.SprintJumped += (now, dash, attack) => {
                if (!move.Active) return;
                chain.Begin(now);
                attempt.Next.Begin(QueuedAction.Attack, now, attack);
                wasSprinting = true;
                move.Confirm(Mark.Sprint);
                move.Confirm(Mark.Jump);
                if (dash.Released) move.Confirm(Mark.ReleaseDash);
            };
            jumps.SprintSampled += sprint => {
                if (sprint.Released && attempt.Next.Waiting == Watch.Attack) move.Confirm(Mark.ReleaseDash);
            };
            jumps.Downspiked += (now, held, queued) => {
                if (chain.Accept(Mark.DownAttack, now, attempt.Next.Delay(now)))
                    attempt.Next.Begin(QueuedAction.Dash, now, new(false, queued, held));
            };
            jumps.Landed += now => {
                if (attempt.Next.Waiting == Watch.Attack) Miss();
                else if (chain.Active) landed ??= now;
            };
            jumps.Dashed += (dash, _, _) => Finish(dash.Time);
            jumps.AirborneUpdated += (now, sprinting, spiking) => {
                if (!chain.Active) return;
                if (chain.Expired(now) || !InRecovery(now)) Miss();
                else if (sprinting && !wasSprinting && !spiking) Finish(now);
                wasSprinting = sprinting;
            };

            bool InRecovery(Tick now) => !landed.HasValue || now.Within(landed, 400);

            void Finish(Tick now) {
                if (!InRecovery(now) || !chain.Accept(Mark.Dash, now, attempt.Next.Delay(now))) return;
                move.RecordOutcome("Pogo dash chained", chain.Times);
                attempt.Reset();
            }

            void Miss() {
                if (attempt.Next.Requested)
                    move.Report(Verdict.Missed, attempt.Next.Waiting != Watch.Attack ? "Repress Sprint as the pogo finishes."
                        : jumps.SprintHeld ? "Release Sprint before the down attack." : "Press Down and Attack sooner.");
                attempt.Reset();
            }

            attempt.Cleared += () => {
                chain.Reset();
                landed = null;
            };
        });
}
