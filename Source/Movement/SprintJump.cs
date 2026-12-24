using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

internal sealed class SprintJump(PracticeSession session) {
    private const Technique Step = Technique.StepJump;
    private const Technique Hold = Technique.LazymanJump;
    private const Technique Sprint = Technique.SprintJump;

    private enum Phase { None, Anticipation, Launch, Rising }
    private Attempt<Phase> buffered;
    private StepBuffer buffer;
    private RepressWindow repress;
    private bool releasedInDip, broken, uncertain;

    internal bool Tracking => buffered.Active;
    internal bool Rejump => buffered.Stage == Phase.Rising && releasedInDip && repress.Gap.HasValue;
    private bool ContinuousHold => Tracking && !repress.Release.HasValue && !repress.Gap.HasValue && !uncertain;

    internal void GroundDash() => Both(Mark.Dash);

    internal void Observe(Tick now, Edge dash, Edge jump, bool groundDash) {
        if (!Tracking) {
            bool released = buffer.Released;
            buffer.Observe(now, dash, jump, groundDash);
            if (released && !buffer.Released) Cancel();
            else if (dash == Edge.Released && buffer.Released) Both(Mark.ReleaseDash);
            if (buffer.Buffered && jump == Edge.Pressed) session.Confirm(Step, Mark.Buffer);
            return;
        }
        if (buffered.Expired(now, 1500)) {
            Cancel();
            return;
        }
        if (repress.Gap.HasValue) {
            broken |= jump == Edge.Released;
            return;
        }
        if (jump == Edge.Released) {
            releasedInDip = buffered.Stage == Phase.Anticipation;
            session.Cancel(Hold);
            if (releasedInDip) session.Confirm(Step, Mark.ReleaseJump);
        }
        repress.Observe(now, jump, 1500);
    }

    private void Both(Mark mark) {
        session.Confirm(Step, mark);
        session.Confirm(Hold, mark);
    }

    internal void Begin(Tick now) {
        if (Tracking) Cancel();
        if (buffer.Consume(now)) buffered.Begin(Phase.Anticipation, now);
    }

    internal void ExitDip(Tick now, bool launched) {
        if (buffered.Stage != Phase.Anticipation) return;
        if (launched) buffered.Advance(Phase.Launch, now);
        else Cancel();
    }

    internal void Launch(Tick now, bool jumpHeld) {
        buffer = default;
        if (Tracking) buffered.Advance(Phase.Rising, now);
        if (jumpHeld && ContinuousHold) session.Confirm(Hold, Mark.Buffer);
        session.Confirm(Sprint, Mark.Sprint);
        if (jumpHeld) session.Confirm(Sprint, Mark.Jump);
    }

    internal void InputCleared() {
        buffer = default;
        if (Tracking) uncertain = true;
    }

    internal void Complete(in JumpRise rise, bool level, bool held, StepJumpMode mode) {
        float extra = rise.Height - HeightReference.FullHeight;
        bool gained = rise.Height > HeightReference.Full.Maximum;
        if (level && session.Watches(Sprint)) ReportSprint(rise, extra);
        bool lazy = held && ContinuousHold;
        bool step = Rejump;
        if (step && !broken && held && !uncertain) session.Confirm(Step, Mark.Finish);
        if (lazy && gained) session.Confirm(Hold, Mark.Finish);

        if (step && session.Tracks(Step)) ReportStep(held, gained, extra);
        else if (lazy && gained && session.Tracks(Hold))
            session.Report(Hold, Verdict.Observed, "Jump held", new(new Measure(Metric.HeightGain, extra)));
        else if ((step || lazy) && !(level && session.Tracks(Sprint)) && (mode == StepJumpMode.EveryJump ||
            mode == (gained ? StepJumpMode.OnlyStepjump : StepJumpMode.WarnNonStepjump)))
            session.Notice("Jump height", $"{extra:+0.000;-0.000;0.000} units vs regular jump");
        Cancel();
    }

    private void ReportSprint(in JumpRise rise, float extra) {
        bool high = rise.Height > HeightReference.Full.Maximum;
        bool low = rise.Height < HeightReference.Full.Minimum;
        if (rise.Held) session.Confirm(Sprint, Mark.Finish);
        var (grade, cue) = high ? (Verdict.Observed, "Above full height")
            : !low ? (Verdict.Good, "Full height")
            : !rise.Held ? (Verdict.Almost, "Hold Jump longer.")
            : (Verdict.Observed, "Below full height");
        session.Report(Sprint, grade, cue, new(new Measure(Metric.HeightGain, extra), new Measure(Metric.Peak, rise.Height)));
    }

    private void ReportStep(bool held, bool gained, float extra) {
        var grade = broken || !held ? Verdict.Almost : uncertain || !gained || !repress.Delay.HasValue
            ? Verdict.Observed : session.Grade(Step, repress.Delay.Value);
        string cue = broken || !held ? "Keep Jump held after the repress."
            : uncertain ? "Jump input reset" : !gained ? "No extra height"
            : grade == Verdict.Almost ? "Repress Jump sooner." : "Jump repressed and held";
        session.Report(Step, grade, cue, new(Measure.Time(Metric.Repress, repress.Delay),
            new Measure(Metric.HeightGain, extra), Measure.Time(Metric.Gap, repress.Gap)));
    }

    internal void Cancel() {
        if (Tracking || buffer.Released) {
            session.Cancel(Step);
            session.Cancel(Hold);
        }
        buffer = default;
        buffered.Reset();
        repress.Reset();
        releasedInDip = broken = uncertain = false;
    }
}
