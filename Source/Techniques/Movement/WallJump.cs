using SpeedrunGym.Gameplay;
using SpeedrunGym.Gameplay.Movement;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.JumpSequences;

namespace SpeedrunGym.Techniques.Movement;

internal static class WallJump {
	private static readonly Metric QueueDelay = new("Walljump", MetricFormat.Offset);
	private static readonly Metric PastReach = new("Past walljump reach");
	private static readonly Metric QueueWait = new("Time in queue", MetricFormat.Duration);

	internal static void Define(PracticeSession session) {
		PracticeInputs input = session.Inputs;
		WallJumps wall = session.Walls;
		Sequence queue = session.Movement("walljump", "Queued walljump")
								.Group("Jumps", TechniqueIcon.WallJump)
								.Describe("Queue Jump while approaching the wall. Use Wall cling to time a jump from contact.")
								.Target("Jump as soon as the wall comes within reach.")
								.Score(QueueDelay, "Queue Jump sooner.")
								.Sequence(requires: Ability.WallJump | Ability.WallQueue);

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
							  new Measurements(Measurement.Time(PastReach, delay)));
			else
				queue.Publish(Verdict.Missed, "Press Jump once the wall is in reach.",
							  new Measurements(Measurement.Time(QueueDelay, delay)));
		});
		queue.On(wall.WallBlocked, block => {
			if (block is { Reason: WallBlock.NoDirection, DirectionBlocked: false })
				queue.Report(Verdict.Missed, "Hold a direction when pressing Jump.");
			else
				queue.Report(Verdict.Observed, block.Reason switch {
					WallBlock.NonSlider => "This wall blocks sliding.",
					WallBlock.DownDash => "Downward dash blocked the queue.",
					_ => block.DirectionBlocked ? "Direction held but movement was blocked." : "Jump did not queue."
				});
		});
	}

	private static void GradeQueue(Sequence queue, WallLaunch jump, float? height) {
		Measurement? delay = Measurement.Time(Repress, jump.Repress);
		Measurement? cling = Measurement.Time(ClingTime, jump.Cling);
		Measurement? rise = WallRise(height);
		if (jump.Wait is { } wait) {
			Measurement? extra = wait.Frames > 0 ? Measurement.Time(QueueWait, wait) : cling;
			queue.Record("Queued walljump confirmed",
						 new Measurements(Measurement.Time(QueueDelay, jump.Queue), delay, extra, rise));
		}
		else if (jump.ShortQueue) {
			queue.Publish(Verdict.Almost, "Queue Jump before touching the wall.",
						  new Measurements(Measurement.Time(Composition.Duration, jump.Queue), delay, cling, rise));
		}
		else {
			queue.Publish(Verdict.Observed, "Contact walljump confirmed",
						  new Measurements(Measurement.Time(Composition.Duration, jump.Touch), delay, cling, rise));
		}
	}
}
