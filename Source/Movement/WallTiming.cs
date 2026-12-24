using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

internal enum WallBlock { Clear, OutOfReach, NoDirection, NonSlider, TooShort, DownDash, Locked }

internal sealed class WallTiming(PracticeSession session) {
    private const Technique Queue = Technique.WallJump;
    private const Technique Cling = Technique.WallCling;
    private const Technique Repress = Technique.JumpRepress;
    private ContactSpan reach, contact, sliding;
    private bool approaching, pressingWall;
    private Pending<Interval?> accepted;
    private Pending<float?> early;
    private Tick lastEligible;
    private Tick? closed;
    private RepressWindow release;
    private Interval? heldCling;
    private Interval? repress, gap;
    private WallTakeoff? rising;
    private Tick? launch;

    private readonly struct WallTakeoff(Interval? queue, Interval? wait, Interval? touch, Interval? cling,
        Interval? delay, bool queued) {
        internal Interval? Queue { get; } = queue;
        internal Interval? Wait { get; } = wait;
        internal Interval? Touch { get; } = touch;
        internal Interval? Cling { get; } = cling;
        internal Interval? Repress { get; } = delay;
        internal bool Queued { get; } = queued;
    }

    internal bool Measuring => rising.HasValue;
    internal bool HasRepress => repress.HasValue;
    internal bool Launched(Tick now) => launch?.Frame == now.Frame;
    internal bool JustLeftReach(Tick now) => now.Within(closed, 200);

    internal void ObserveContact(Tick now, bool touching, bool clinging, bool toward) {
        if (!touching && contact.Since.HasValue && !heldCling.HasValue) session.Progress.Cancel(Cling);
        contact.Observe(now, touching);
        if (touching && toward && !pressingWall) session.Progress.Confirm(Cling, Mark.Move);
        pressingWall = touching && toward;
        bool starting = clinging && !sliding.Since.HasValue;
        sliding.Observe(now, clinging);
        if (starting) session.Progress.Confirm(Cling, Mark.Cling);
    }

    internal void ObserveReach(Tick now, WallBlock reason, bool toward) {
        bool clear = reason == WallBlock.Clear;
        if (clear && toward && !approaching) session.Progress.Confirm(Queue, Mark.Move);
        approaching = clear && toward;
        if (clear) {
            lastEligible = now;
            closed = null;
        }
        else if (reach.Since.HasValue) {
            closed = now;
            if (!accepted.Active) session.Progress.Cancel(Queue);
        }
        reach.Observe(now, clear);
    }

    internal void Queued(Tick now) {
        accepted.Set(now, reach.Duration(now));
        early.Clear();
    }

    internal void BeforeJump(Tick now, Edge jump, bool grounded, bool dashing, bool queued, bool buffered) {
        if (!queued) ClearQueue();
        if (repress.HasValue && (jump == Edge.Pressed || grounded || dashing || !queued && !buffered))
            FinishRepress(merged: false);
        if (grounded) ClearContact();
        if (grounded || dashing) {
            ClearInput();
            return;
        }
        if (jump == Edge.Pressed) heldCling = sliding.Duration(now);
        if (jump == Edge.Released) session.Progress.Confirm(Repress, Mark.ReleaseJump);
        bool waiting = release.Release.HasValue;
        if (!release.Observe(now, jump)) {
            if (waiting && !release.Release.HasValue) session.Progress.Cancel(Repress);
            return;
        }

        gap = release.Gap;
        repress = release.Delay;
        session.Progress.Confirm(Repress, Mark.Finish);
        // Defer only a press that a tracked walljump might absorb.
        if (!heldCling.HasValue || !session.Options.Tracks(Cling)) FinishRepress(merged: false, keepDelay: true);
    }

    private void FinishRepress(bool merged, bool keepDelay = false) {
        if (gap.HasValue && repress is { } delay)
            session.Report(Repress, "Jump repressed on time",
                new(Measure.Time(Metric.Repress, delay), Measure.Time(Metric.Gap, gap)), merged: merged);
        gap = null;
        if (!keepDelay) repress = null;
    }

    internal void Launch(Tick now, bool fromQueue) {
        launch = now;
        bool queued = fromQueue && accepted.Active;
        var queue = queued ? accepted.Value : reach.Duration(now);
        var touch = contact.Duration(now);
        if (queued) {
            session.Progress.Confirm(Queue, Mark.Buffer);
            session.Progress.Confirm(Queue, Mark.Finish);
        }
        else session.Progress.Cancel(Queue);
        if (heldCling.HasValue) session.Progress.Confirm(Cling, Mark.Finish);
        bool reportQueue = session.Options.Tracks(Queue) &&
            (queued || queue is { Milliseconds: < 150 } || touch is { Milliseconds: < 150 });
        bool reportCling = heldCling.HasValue && session.Options.Tracks(Cling);
        if (reportQueue || reportCling)
            rising = new WallTakeoff(queue, queued ? now - accepted.At : null, touch, heldCling, repress, queued);
        FinishRepress(reportCling);
        ClearContact();
    }

    internal void Peak(float? height) {
        if (rising is not { } jump) return;
        rising = null;
        Measure? rise = height is > 0 ? new Measure(Metric.WallRise, height.Value) : null;
        var cling = Measure.Time(Metric.WallCling, jump.Cling);
        var delay = Measure.Time(Metric.Repress, jump.Repress);
        if (session.Options.Tracks(Queue)) ReportLaunch(jump, rise, delay, cling);
        if (jump.Cling.HasValue) session.Report(Cling, "Walljump on time", new(cling, delay, rise));
    }

    private void ReportLaunch(in WallTakeoff jump, Measure? rise, Measure? delay, Measure? cling) {
        if (jump.Queued) {
            var extra = jump.Wait is { Frames: > 0 } ? Measure.Time(Metric.QueueWait, jump.Wait) : cling;
            session.Report(Queue, "Queued walljump confirmed",
                new(Measure.Time(Metric.WallJump, jump.Queue), delay, extra, rise));
        }
        else if (jump.Queue is { Milliseconds: < 150 })
            session.Report(Queue, Verdict.Almost, "Queue Jump before touching the wall.",
                new(Measure.Time(Metric.WallJump, jump.Queue), delay, cling, rise));
        else if (jump.Touch is { Milliseconds: < 150 })
            session.Report(Queue, Verdict.Observed, "Contact walljump confirmed",
                new(Measure.Time(Metric.Duration, jump.Touch), delay, cling, rise));
    }

    internal void ReleaseBuffer(bool queued, bool buffered) {
        if (!queued && !buffered && heldCling.HasValue) {
            if (!contact.Since.HasValue) session.Progress.Cancel(Cling);
            heldCling = null;
        }
        if (queued) early.Clear();
        else ClearQueue();
    }

    private void ClearQueue() {
        if (!accepted.Active) return;
        if (!reach.Since.HasValue) session.Progress.Cancel(Queue);
        accepted.Clear();
    }

    internal void Miss(Tick now, WallBlock block, float? distance, bool directionBlocked) {
        early.Clear();
        session.Progress.Cancel(Queue);
        if (block == WallBlock.NoDirection)
            session.Report(Queue, Verdict.Missed, "Hold a direction when pressing Jump.");
        else if (reach.Since.HasValue)
            session.Report(Queue, Verdict.Observed, directionBlocked ? "Direction held but movement was blocked." : "Jump did not queue.");
        else if (JustLeftReach(now))
            session.Report(Queue, Verdict.Missed, "Press Jump before leaving walljump reach.",
                new(Measure.Time(Metric.WallJump, now - lastEligible)));
        else if (block == WallBlock.OutOfReach) early.Set(now, distance);
        else if (block != WallBlock.Locked)
            session.Report(Queue, Verdict.Observed, block switch {
                WallBlock.NonSlider => "This wall blocks sliding.",
                WallBlock.TooShort => "This wall is too short.",
                _ => "Downward dash blocked the queue.",
            });
    }

    internal void SettleMiss(Tick now) {
        if (!early.Active) return;
        if (!early.Recent(now, 200)) {
            if (early.Value is { } distance)
                session.Report(Queue, Verdict.Missed, "Move closer before pressing Jump.", new(new Measure(Metric.Distance, distance)));
        }
        else if (reach.Since is { } opened)
            session.Report(Queue, Verdict.Missed, "Press Jump once the wall is in reach.", new(Measure.Time(Metric.WallJump, early.At - opened)));
        else return;
        early.Clear();
    }

    private void ClearContact() {
        if (contact.Since.HasValue || sliding.Since.HasValue || heldCling.HasValue) session.Progress.Cancel(Cling);
        if (reach.Since.HasValue || accepted.Active) session.Progress.Cancel(Queue);
        sliding = reach = contact = default;
        approaching = pressingWall = false;
        accepted.Clear();
        early.Clear();
        heldCling = null;
        closed = null;
    }

    internal void ClearInput() {
        if (release.Release.HasValue) session.Progress.Cancel(Repress);
        release.Reset();
    }

    internal void Reset() {
        rising = null;
        repress = gap = null;
        ClearContact();
        ClearInput();
        launch = null;
    }
}
