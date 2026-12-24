using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique WallJump = new(
        "walljump", "Queued walljump", Category.Movement, "Jumps", "Wall_Jump_Prompt",
        Watch.Jump | Watch.Move, order: 80,
        variations: [Line(At(Mark.Move, Press(Control.Move, "toward wall")),
            At(Mark.Buffer, Buffer(Control.Jump, "before contact")))],
        description: "Queue Jump while approaching the wall. Use Wall cling to time a jump from contact.",
        target: "Jump as soon as the wall comes within reach.", timing: new(60, [Metric.WallJump]),
        requires: Requirement.WalljumpQueue,
        compose: static (play, move) => {
            var wall = play.Walls;
            wall.Configuring += () => wall.ReadReach |= move.Active;
            wall.AllowCloakless |= move.Capabilities.CloaklessWalljumpQueue == Support.Supported;
            wall.Approached += () => move.Confirm(Mark.Move);
            wall.ReachLost += move.Cancel;
            wall.TookOff += jump => {
                if (jump.Wait.HasValue) {
                    move.Confirm(Mark.Buffer);
                    move.Confirm(Mark.Finish);
                }
                if (move.Tracked && NearWall(jump)) wall.MeasureRise(jump);
            };
            wall.Peaked += (jump, height) => {
                if (!NearWall(jump)) return;
                var cling = Measure.Time(Metric.WallCling, jump.Cling);
                var delay = Measure.Time(Metric.Repress, jump.Repress);
                var rise = Measure.WallRise(height);
                if (jump.Wait is { } wait) {
                    var extra = wait.Frames > 0 ? Measure.Time(Metric.QueueWait, wait) : cling;
                    move.RecordOutcome("Queued walljump confirmed",
                        new(Measure.Time(Metric.WallJump, jump.Queue), delay, extra, rise));
                }
                else if (jump.Queue is { Milliseconds: < 150 })
                    move.RecordOutcome(Verdict.Almost, "Queue Jump before touching the wall.",
                        new(Measure.Time(Metric.Duration, jump.Queue), delay, cling, rise));
                else
                    move.RecordOutcome(Verdict.Observed, "Contact walljump confirmed",
                        new(Measure.Time(Metric.Duration, jump.Touch), delay, cling, rise));
            };
            wall.OutsideReach += delay => {
                if (delay.Milliseconds > 0)
                    move.RecordOutcome(Verdict.Missed, "Press Jump before leaving walljump reach.",
                        new(Measure.Time(Metric.PastReach, delay)));
                else move.RecordOutcome(Verdict.Missed, "Press Jump once the wall is in reach.",
                    new(Measure.Time(Metric.WallJump, delay)));
            };
            wall.Short += distance => move.RecordOutcome(Verdict.Missed, "Move closer before pressing Jump.",
                new(new Measure(Metric.Distance, distance)));
            wall.Blocked += (reason, blocked) => {
                if (reason == WallBlock.NoDirection)
                    move.Report(Verdict.Missed, "Hold a direction when pressing Jump.");
                else move.Report(Verdict.Observed, reason switch {
                    WallBlock.NonSlider => "This wall blocks sliding.",
                    WallBlock.TooShort => "This wall is too short.",
                    WallBlock.DownDash => "Downward dash blocked the queue.",
                    _ => blocked ? "Direction held but movement was blocked." : "Jump did not queue."
                });
            };

            static bool NearWall(WallTakeoff jump) =>
                jump.Wait.HasValue || jump.Queue is { Milliseconds: < 150 } || jump.Touch is { Milliseconds: < 150 };
        });
}
