using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class Silkspear(PracticeSession session) {
    private const Technique Release = Technique.Silkspear;
    private const Technique Wall = Technique.WallSpear;
    private const Technique Turn = Technique.TurnaroundSpear;
    private const Technique Land = Technique.LandingSpear;
    private const Technique Direction = Technique.SpearDirection;
    private const int LandingMs = 250;

    private FollowUp cast;
    private bool buffered;
    private bool queueExpired;
    private bool? neutral;
    private bool verticalClear;
    private Interval? delay;
    private int? failedFrame;
    private Tick? landing;

    private Technique? technique;
    private Tick started;
    private bool fired;
    private bool hit;
    private bool cancelledAtWall;
    private Interval? landingOffset;

    internal bool Waiting => cast.Active;
    internal bool WatchingWall => fired && session.Watches(Wall);

    internal void Open(Technique source, Tick now) {
        ClearOpener();
        session.Confirm(Direction, Mark.Ready);
        if (session.Watches(source)) cast.Begin(Control.QuickCast, now);
    }

    internal void Observe(Tick now, ActionSample sample, bool skillSelected, bool pastQueueLimit) {
        cast.Observe(now, Control.QuickCast, sample);
        if (sample.Pressed) queueExpired = false;
        else if (buffered && pastQueueLimit) queueExpired = true;
        buffered = skillSelected && sample.Queued && !sample.Available;
    }

    internal void Capture(Tick now, ActionSample input, bool noMovement, bool clear) {
        neutral = noMovement;
        verticalClear = clear;
        if (clear) session.Confirm(Direction, Mark.Direction);
        if (!cast.Active || !input.Available) return;
        cast.Observe(now, Control.QuickCast, input);
        cast.BeforeAction(now, Control.QuickCast);
        delay = cast.Delay(now);
        buffered = input.Queued;
        queueExpired = false;
    }

    internal void Expire(Technique source, Tick now) {
        if (queueExpired && delay == null && cast.LiveDelay(now).HasValue)
            session.Report(source, Verdict.Missed, "Cast later. The buffer expired.", compact: "Cast later");
        CancelOpener(source);
    }

    internal void CancelOpener(Technique source) {
        session.Cancel(source);
        session.Cancel(Direction);
        ClearOpener();
    }

    private void ClearOpener() {
        cast = default;
        queueExpired = buffered = false;
        delay = null;
        neutral = null;
        verticalClear = false;
    }

    internal void DirectionalInput(Tick now) => failedFrame = now.Frame;

    internal void FinishFrame(Tick now) {
        // A successful throw later in the same update supersedes tool selection failure.
        if (failedFrame is not { } frame || now.Frame <= frame) return;
        failedFrame = null;
        session.Cancel(Direction);
        session.Report(Direction, Verdict.Observed, "Release Up and Down before spearing.");
    }

    internal void Start(Tick now, Technique? source, bool turning) {
        failedFrame = null;
        CancelThrow();
        started = now;
        technique = source ?? (turning ? Turn : Release);
        if (technique == Release && landing.HasValue && now.Within(landing, LandingMs)) {
            technique = Land;
            landingOffset = now - landing.Value;
        }

        if (technique == Turn) {
            session.Confirm(Turn, Mark.Turn);
            session.Confirm(Turn, Mark.Cast);
        }
        if (source is { } opener && neutral.HasValue) {
            int variant = neutral.Value ? 0 : 1;
            if (opener != Technique.PogoSpear || verticalClear) session.Confirm(opener, Mark.Direction, variant);
            session.Confirm(opener, Mark.Cast, variant);
            if (verticalClear) session.Confirm(Direction, Mark.Cast);
        }
        session.Confirm(Release, Mark.Cast);
        session.Confirm(Wall, Mark.Cast);
        cast = default;
    }

    internal void OnLanding(Tick now) {
        landing = now;
        if (!fired && technique == Release && now.Within(started, LandingMs)) {
            technique = Land;
            landingOffset = started - now;
        }
    }

    internal void OnRelease() {
        if (technique is not { } move || fired) return;
        fired = true;
        session.Confirm(Release, Mark.Finish);
        if (move is Technique.PogoSpear or Technique.DashAttackSpear) {
            if (neutral.HasValue) {
                session.Confirm(move, Mark.Finish, neutral.Value ? 0 : 1);
                if (verticalClear) session.Confirm(Direction, Mark.Finish);
            }
            // Damage can interrupt recovery after a successful release.
            if (session.Tracks(move)) ReportCast(move);
            ClearOpener();
        }
        else if (move == Land || move == Turn) session.Confirm(move, Mark.Finish);
    }

    private void ReportCast(Technique move) {
        if (!neutral.HasValue) {
            session.Report(move, Verdict.Observed, "Spear released");
            return;
        }

        string text = neutral.Value ? "Low spear" : "Rising spear";
        if (buffered) text += " buffered";
        session.Timing(move, text, Measure.Time(Metric.CastDelay, delay),
            new Measure(Metric.CastDirection, neutral.Value ? 0 : 1));
    }

    internal void OnHit() {
        if (!WatchingWall) return;
        hit = true;
        if (cancelledAtWall) session.Confirm(Wall, Mark.Finish);
    }

    internal void OnWall() {
        if (!WatchingWall) return;
        cancelledAtWall = true;
        if (hit) session.Confirm(Wall, Mark.Finish);
    }

    internal void Recover() {
        if (technique is not { } move) return;
        if (!fired) {
            session.Report(session.Tracks(move) ? move : Release, Verdict.Missed, "Let the spear release before cancelling.");
        }
        else if (cancelledAtWall && session.Tracks(Wall)) {
            session.Report(Wall, hit ? Verdict.Good : Verdict.Almost,
                hit ? "Wall cancel confirmed" : "Line up a target before the wall.");
        }
        else if (!session.Tracks(move) || move == Release)
            session.Report(Release, Verdict.Observed, "Spear released");
        else if (move == Turn)
            session.Report(Turn, Verdict.Observed, "Cast during the turn");
        else if (move == Land)
            session.Report(Land, Verdict.Observed, "Cast near landing", new(Measure.Time(Metric.LandingOffset, landingOffset)));
        CancelThrow();
    }

    internal void CancelThrow() {
        if (technique is not { } move) return;
        session.Cancel(move);
        session.Cancel(Release);
        session.Cancel(Wall);
        technique = null;
        fired = hit = cancelledAtWall = false;
        landingOffset = null;
    }

    internal void Reset() {
        CancelThrow();
        ClearOpener();
        failedFrame = null;
        landing = null;
    }
}
