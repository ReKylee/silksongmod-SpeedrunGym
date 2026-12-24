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
    private bool preparing, releasedInDip, broken, uncertain;

    internal bool Tracking => buffered.Active;
    internal bool Anticipating => buffered.Stage == Phase.Anticipation;
    internal bool Rejump => buffered.Stage == Phase.Rising && releasedInDip && repress.Gap.HasValue;
    private bool ContinuousHold => Tracking && !repress.Release.HasValue && !repress.Gap.HasValue && !uncertain;

    internal void GroundDash() {
        preparing = true;
        Both(Mark.Dash);
    }

    internal void Observe(Tick now, Edge dash, Edge jump, bool groundDash) {
        if (!Tracking) {
            bool released = buffer.Released;
            buffer.Observe(now, dash, jump, groundDash);
            if (!buffer.Released && (released || preparing && !groundDash)) Reset();
            else if (dash == Edge.Released && buffer.Released) Both(Mark.ReleaseDash);
            if (buffer.Buffered && jump == Edge.Pressed) session.Progress.Confirm(Step, Mark.Buffer);
            return;
        }
        if (buffered.Expired(now, 1500)) {
            Reset();
            return;
        }
        if (repress.Gap.HasValue) {
            broken |= jump == Edge.Released;
            return;
        }
        if (jump == Edge.Released) {
            releasedInDip = Anticipating;
            session.Progress.Cancel(Hold);
            if (releasedInDip) session.Progress.Confirm(Step, Mark.ReleaseJump);
        }
        repress.Observe(now, jump, 1500);
    }

    private void Both(Mark mark) {
        session.Progress.Confirm(Step, mark);
        session.Progress.Confirm(Hold, mark);
    }

    internal void Begin(Tick now) {
        if (buffer.Consume(now)) buffered.Enter(Phase.Anticipation, now);
        else Reset();
    }

    internal void ExitDip(Tick now, bool launched) {
        if (!Anticipating) return;
        if (launched) buffered.Enter(Phase.Launch, now);
        else Reset();
    }

    internal void Launch(Tick now, bool jumpHeld) {
        if (Tracking) buffered.Enter(Phase.Rising, now);
        else Reset();
        if (jumpHeld && ContinuousHold) session.Progress.Confirm(Hold, Mark.Buffer);
        session.Progress.Confirm(Sprint, Mark.Sprint);
        if (jumpHeld) session.Progress.Confirm(Sprint, Mark.Jump);
    }

    internal void InputCleared() {
        if (Tracking) uncertain = true;
        else if (preparing || buffer.Released) Reset();
    }

    internal void Complete(in JumpRise rise, bool level, bool held, StepJumpMode mode) {
        float extra = rise.Height - HeightReference.FullHeight;
        bool gained = rise.Height > HeightReference.Full.Maximum;
        if (level && session.Options.Watches(Sprint)) ReportSprint(rise, extra);
        bool lazy = held && ContinuousHold;
        bool step = Rejump;
        if (step && !broken && held && !uncertain) session.Progress.Confirm(Step, Mark.Finish);
        if (lazy && gained) session.Progress.Confirm(Hold, Mark.Finish);

        if (step && session.Options.Tracks(Step)) ReportStep(held, gained, extra);
        else if (lazy && gained && session.Options.Tracks(Hold))
            session.Report(Hold, Verdict.Observed, "Jump held", new(new Measure(Metric.HeightGain, extra)));
        else if ((step || lazy) && !(level && session.Options.Tracks(Sprint)) && (mode == StepJumpMode.EveryJump ||
            mode == (gained ? StepJumpMode.OnlyStepjump : StepJumpMode.WarnNonStepjump)))
            session.Notice("Jump height", $"{extra:+0.000;-0.000;0.000} units vs regular jump");
        Reset();
    }

    private void ReportSprint(in JumpRise rise, float extra) {
        bool high = rise.Height > HeightReference.Full.Maximum;
        bool low = rise.Height < HeightReference.Full.Minimum;
        if (rise.Held) session.Progress.Confirm(Sprint, Mark.Finish);
        var (grade, cue) = high ? (Verdict.Observed, "Above full height")
            : !low ? (Verdict.Good, "Full height")
            : !rise.Held ? (Verdict.Almost, "Hold Jump longer.")
            : (Verdict.Observed, "Below full height");
        session.Report(Sprint, grade, cue, new(new Measure(Metric.HeightGain, extra), new Measure(Metric.Peak, rise.Height)));
    }

    private void ReportStep(bool held, bool gained, float extra) {
        var data = new Measurements(Measure.Time(Metric.Repress, repress.Delay),
            new Measure(Metric.HeightGain, extra), Measure.Time(Metric.Gap, repress.Gap));
        if (broken || !held) session.Report(Step, Verdict.Almost, "Keep Jump held after the repress.", data);
        else if (uncertain || !gained)
            session.Report(Step, Verdict.Observed, uncertain ? "Jump input reset" : "No extra height", data);
        else session.Report(Step, "Jump repressed and held", data);
    }

    internal void Reset() {
        session.Progress.Cancel(Sprint);
        if (preparing || Tracking || buffer.Released) {
            session.Progress.Cancel(Step);
            session.Progress.Cancel(Hold);
        }
        buffer = default;
        buffered.Reset();
        repress.Reset();
        preparing = releasedInDip = broken = uncertain = false;
    }
}
