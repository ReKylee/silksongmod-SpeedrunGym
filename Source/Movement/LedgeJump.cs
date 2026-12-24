using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

internal sealed class LedgeJump(PracticeSession session) {
    private const Technique Key = Technique.CoyoteJump;
    private ContactSpan ground;
    private Tick? departure, lastGrace, press;
    private bool preparing, groundedBuffer;

    internal void GroundDash() {
        preparing = true;
        session.Progress.Confirm(Key, Mark.Dash);
    }

    internal void ObserveFloor(Tick now, bool grounded, bool jumping, bool jumpRequested = false) {
        if (grounded) {
            if (!ground.Since.HasValue) Reset();
            ground.Observe(now, true);
            return;
        }
        if (jumpRequested && departure.HasValue) return;
        if (jumpRequested || jumping) {
            Reset();
            return;
        }
        if (!ground.Since.HasValue) return;
        ground.Observe(now, false);
        departure = now;
        groundedBuffer = press.HasValue;
    }

    internal void ObserveInput(Tick now, Edge jump, bool dashing, int grace) {
        if (ground.Since.HasValue) {
            if (dashing && jump == Edge.Pressed) {
                press = now;
                session.Progress.Confirm(Key, Mark.Buffer);
            }
            else if ((preparing || press.HasValue) && (!dashing || jump == Edge.Released)) {
                session.Progress.Cancel(Key);
                preparing = false;
                press = null;
            }
            return;
        }
        if (!departure.HasValue) return;
        if (jump == Edge.Pressed) press ??= now;
        if (grace > 0) lastGrace = now;
    }

    internal void Launch(Tick now) {
        if (departure is { } left && now.Within(left, 400)) {
            if (groundedBuffer) session.Progress.Confirm(Key, Mark.Finish);
            session.Report(Key, Verdict.Good, "Coyote jump confirmed", new(Measure.Time(Metric.CoyoteWindow, now - left)));
        }
        Reset();
    }

    internal void Settle(Tick now, bool interrupted, bool cloakOrWings, bool grace, bool pending) {
        if (!departure.HasValue) return;
        if (interrupted || !groundedBuffer && cloakOrWings || !now.Within(departure, 400)) {
            Reset();
            return;
        }
        if (grace || pending || press is not { } pressed) return;
        Interval? late = lastGrace is { } end && pressed.Frame > end.Frame ? pressed - end : null;
        session.Report(Key, Verdict.Missed, groundedBuffer ? "Start the dash farther from the edge." : "Press Jump sooner.",
            new(Measure.Time(Metric.Coyote, late)));
        Reset();
    }

    internal void Reset() {
        if (preparing || press.HasValue) session.Progress.Cancel(Key);
        ground = default;
        departure = lastGrace = press = null;
        preparing = groundedBuffer = false;
    }
}
