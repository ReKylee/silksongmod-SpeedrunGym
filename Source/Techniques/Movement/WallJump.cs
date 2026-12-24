using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.JumpSequences;

namespace SpeedrunGym.Techniques.Movement;

internal static class WallJump {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var wall = session.Walls;
        var queue = session.Movement("walljump", "Queued walljump")
            .Group("Jumps", "Wall_Jump_Prompt")
            .Describe("Queue Jump while approaching the wall. Use Wall cling to time a jump from contact.")
            .Target("Jump as soon as the wall comes within reach.")
            .Route(requires: Ability.WallJump | Ability.WallQueue);
        queue.Entry!.Timing.Require(Metric.WallJump, "Queue Jump sooner.");

        queue.When(wall.ReachStarted, Press(input.Move, "toward wall"))
            .Until(wall.ReachLost)
            .When(wall.Launched, Press(input.Jump, "buffer before contact"))
            .If(jump => jump.Wait.HasValue)
            .Do(_ => queue.Confirm());
        queue.On(wall.WallPeak, peak => {
            if (peak.Launch.NearWall) GradeQueue(queue, peak.Launch, peak.Rise);
        });
        queue.On(wall.OutsideReach, delay => {
            if (delay.Milliseconds > 0)
                queue.Publish(Verdict.Missed, "Press Jump before leaving walljump reach.",
                    new(Measure.Time(Metric.PastReach, delay)));
            else queue.Publish(Verdict.Missed, "Press Jump once the wall is in reach.",
                new(Measure.Time(Metric.WallJump, delay)));
        });
        queue.On(wall.WallBlocked, block => {
            if (block.Reason == WallBlock.NoDirection && !block.DirectionBlocked)
                queue.Report(Verdict.Missed, "Hold a direction when pressing Jump.");
            else queue.Report(Verdict.Observed, block.Reason switch {
                WallBlock.NonSlider => "This wall blocks sliding.",
                WallBlock.DownDash => "Downward dash blocked the queue.",
                _ => block.DirectionBlocked ? "Direction held but movement was blocked." : "Jump did not queue."
            });
        });
    }

    private static void GradeQueue(Sequence queue, WallLaunch jump, float? height) {
        var delay = Measure.Time(Metric.Repress, jump.Repress);
        var cling = Measure.Time(Metric.WallCling, jump.Cling);
        var rise = Measure.WallRise(height);
        if (jump.Wait is { } wait) {
            var extra = wait.Frames > 0 ? Measure.Time(Metric.QueueWait, wait) : cling;
            queue.Record("Queued walljump confirmed", new(Measure.Time(Metric.WallJump, jump.Queue), delay, extra, rise));
        }
        else if (jump.ShortQueue)
            queue.Publish(Verdict.Almost, "Queue Jump before touching the wall.",
                new(Measure.Time(Metric.Duration, jump.Queue), delay, cling, rise));
        else queue.Publish(Verdict.Observed, "Contact walljump confirmed",
            new(Measure.Time(Metric.Duration, jump.Touch), delay, cling, rise));
    }
}
