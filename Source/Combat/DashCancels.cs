using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class DashCancels(PracticeSession session) {
    private const Technique Double = Technique.DashSlashReset;
    private const Technique Triple = Technique.TripleHit;
    private const Technique SprintDash = Technique.DashAttackDash;
    private const int StepMs = 400;

    private enum Stage { None, Middle, AirDash, Final }
    private Attempt<Stage> chain;
    private ActionPair middle;
    private Interval? secondDelay;
    internal FollowUp Dash;
    internal FollowUp Slash;

    internal bool Enabled => session.Watches(SprintDash) || session.Watches(Double) || session.Watches(Triple);

    internal void OnSprint() {
        if (!chain.Active && !Dash.Active) ConfirmOpening(Mark.Sprint);
    }

    internal void OnSprintAttack(Tick now) {
        Interrupt();
        Dash.Begin(Control.Dash, now);
        ConfirmOpening(Mark.Sprint);
        ConfirmOpening(Mark.SprintAttack);
    }

    internal void OnRelease() {
        if (Dash.Active) ConfirmOpening(Mark.ReleaseDash);
    }

    private void ConfirmOpening(Mark mark) {
        session.Confirm(SprintDash, mark);
        session.Confirm(Double, mark);
        session.Confirm(Triple, mark);
    }

    internal bool OnDash(in DashObservation dash) {
        var now = dash.Time;
        if (chain.Active) {
            if (chain.Stage != Stage.AirDash || !dash.AirDash || dash.Downward) {
                Interrupt();
                return false;
            }

            chain.Advance(Stage.Final, now);
            Slash.Begin(Control.Attack, now, StepMs, queued: dash.AttackQueued);
            session.Confirm(Triple, Mark.AirDash);
            return session.Tracks(Triple);
        }

        if (!Dash.Active) return false;
        var delay = Dash.Delay(now);
        bool timely = delay is { } elapsed
            ? Interval.WithinMargin(elapsed.Milliseconds, StepMs)
            : now.Within(Dash.Start, StepMs);
        session.Confirm(SprintDash, Mark.Finish);
        session.Timing(SprintDash, "Dash attack chained", Measure.Time(Metric.Dash, delay));

        if (dash.Downward || !timely || !(session.Watches(Double) || session.Watches(Triple))) {
            Interrupt();
            return false;
        }

        Dash = default;
        chain.Begin(Stage.Middle, now);
        Slash.Begin(Control.Attack, now, StepMs, queued: dash.AttackQueued);
        session.Confirm(Double, Mark.CancelDash);
        session.Confirm(Triple, Mark.CancelDash);
        return session.Tracks(Double) || session.Tracks(Triple);
    }

    internal void OnJump(Tick now) {
        if (Dash.Active || chain.Stage != Stage.Middle || !session.Watches(Triple) || !middle.Accept(first: true)) {
            Interrupt();
            return;
        }

        // A jump before the middle swing must not restart the slash window.
        if (middle.Complete) BeginAirDash(now);
    }

    internal void OnSwing(in AttackObservation attack) {
        var now = attack.Time;
        if (Dash.Start?.Frame == now.Frame) return;
        if (!Slash.Active || attack.Direction != Swing.Side) {
            if (chain.Stage == Stage.Middle && !middle.First && !middle.Second) {
                var technique = session.Tracks(Double) ? Double : Triple;
                session.Report(technique, Verdict.Almost, "Slash sideways after the dash.", compact: "Slash sideways");
            }
            Interrupt();
            return;
        }

        var delay = Slash.Delay(now);
        Slash = default;
        if (chain.Stage == Stage.Final) {
            session.Confirm(Triple, Mark.Finish);
            session.Timing(Triple, "Three swings registered",
                Measure.Time(Metric.MiddleSlash, secondDelay), Measure.Time(Metric.FinalSlash, delay), "Triple hit");
            Clear();
            return;
        }

        middle.Accept(first: false);
        secondDelay = delay;
        if (!middle.First) {
            session.Confirm(Double, Mark.Finish);
            if (!session.Tracks(Triple)) ReportDouble();
        }

        if (!session.Watches(Triple)) Clear();
        else if (middle.Complete) BeginAirDash(now);
        else chain.Advance(Stage.Middle, now);
    }

    private void BeginAirDash(Tick now) {
        chain.Advance(Stage.AirDash, now);
        session.Confirm(Triple, Mark.MiddlePair);
    }

    internal void OnLanding() {
        if (chain.Stage == Stage.AirDash || chain.Stage == Stage.Middle && middle.First) Interrupt();
    }

    internal void Expire(Tick now) {
        if (Dash.Expired(now) || chain.Expired(now, StepMs)) Interrupt();
    }

    internal void Interrupt() {
        if (!chain.Active && !Dash.Active) return;
        if (chain.Stage == Stage.Middle && middle.Second && session.Tracks(Double)) {
            if (session.Tracks(Triple)) ReportDouble();
        }
        else if (chain.Active && (middle.First || middle.Second)) {
            string cue = chain.Stage switch {
                Stage.AirDash => "Dash forward in the air.",
                Stage.Final => "Slash sideways after the air dash.",
                _ when middle.First => "Slash sideways as you jump.",
                _ => "Jump with the second slash."
            };
            session.Report(Triple, Verdict.Missed, cue);
        }
        session.Cancel(SprintDash);
        session.Cancel(Double);
        session.Cancel(Triple);
        Clear();
    }

    private void ReportDouble() =>
        session.Timing(Double, "Both swings registered", Measure.Time(Metric.SecondSlash, secondDelay));

    internal void Clear() {
        chain.Reset();
        middle = default;
        secondDelay = null;
        Slash = Dash = default;
    }
}
