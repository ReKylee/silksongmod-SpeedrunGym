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

    private enum Stage { None, SprintAttack, Middle, Jumped, Slashed, AirDash, Final }
    private Attempt<Stage> chain;
    private ActionWindow followUp;
    private Interval? secondDelay;

    internal bool Enabled => session.Options.Watches(SprintDash) || session.Options.Watches(Double) || session.Options.Watches(Triple);
    internal Watch Waiting => followUp.Waiting;

    internal void Observe(in ActionObservation observation) => followUp.Observe(observation);

    internal void OnSprint(bool sprinting) {
        if (chain.Active) return;
        if (sprinting) ConfirmOpening(Mark.Sprint);
        else Reset();
    }

    internal void OnSprintAttack(Tick now) {
        Interrupt();
        chain.Enter(Stage.SprintAttack, now);
        followUp.Begin(Control.Dash, now);
        ConfirmOpening(Mark.Sprint);
        ConfirmOpening(Mark.SprintAttack);
    }

    internal void OnRelease() {
        if (chain.Stage == Stage.SprintAttack) ConfirmOpening(Mark.ReleaseDash);
    }

    private void ConfirmOpening(Mark mark) {
        session.Progress.Confirm(SprintDash, mark);
        session.Progress.Confirm(Double, mark);
        session.Progress.Confirm(Triple, mark);
    }

    internal bool OnDash(in DashObservation dash) {
        var now = dash.Time;
        if (chain.Stage == Stage.AirDash && dash.AirDash && !dash.Downward) {
            BeginSlash(Stage.Final, dash);
            session.Progress.Confirm(Triple, Mark.AirDash);
            return session.Options.Tracks(Triple);
        }
        if (chain.Stage != Stage.SprintAttack) {
            Interrupt();
            return false;
        }

        var delay = followUp.Delay(now);
        bool timely = delay is { } elapsed
            ? Interval.WithinMargin(elapsed.Milliseconds, StepMs)
            : now.Within(followUp.Start, StepMs);
        session.Progress.Confirm(SprintDash, Mark.Finish);
        session.Report(SprintDash, "Dash attack chained", new(Measure.Time(Metric.Dash, delay)));

        if (dash.Downward || !timely || !(session.Options.Watches(Double) || session.Options.Watches(Triple))) {
            Reset();
            return false;
        }

        BeginSlash(Stage.Middle, dash);
        session.Progress.Confirm(Double, Mark.CancelDash);
        session.Progress.Confirm(Triple, Mark.CancelDash);
        return session.Options.Tracks(Double) || session.Options.Tracks(Triple);
    }

    private void BeginSlash(Stage stage, in DashObservation dash) {
        chain.Enter(stage, dash.Time);
        followUp.Begin(Control.Attack, dash.Time, new(false, dash.AttackQueued), StepMs);
    }

    internal void OnJump(Tick now) {
        if (!session.Options.Watches(Triple)) {
            Interrupt();
            return;
        }

        // A jump before the middle swing must not restart the slash window.
        if (chain.Stage == Stage.Middle) chain.Enter(Stage.Jumped, now);
        else if (chain.Stage == Stage.Slashed) BeginAirDash(now);
        else Interrupt();
    }

    internal void OnSwing(in AttackObservation attack) {
        var now = attack.Time;
        if (chain.Stage == Stage.SprintAttack && followUp.Start?.Frame == now.Frame) return;
        if (!followUp.Active || chain.Stage == Stage.SprintAttack || attack.Direction != Swing.Side) {
            if (chain.Stage == Stage.Middle) {
                var technique = session.Options.Tracks(Double) ? Double : Triple;
                session.Report(technique, Verdict.Almost, "Slash sideways after the dash.", compact: "Slash sideways");
            }
            Interrupt();
            return;
        }

        var delay = followUp.Delay(now);
        followUp = default;
        if (chain.Stage == Stage.Final) {
            session.Progress.Confirm(Triple, Mark.Finish);
            session.Report(Triple, "Three swings registered",
                new(Measure.Time(Metric.MiddleSlash, secondDelay), Measure.Time(Metric.FinalSlash, delay)), compact: "Triple hit");
            Reset();
            return;
        }

        secondDelay = delay;
        if (chain.Stage == Stage.Jumped) {
            BeginAirDash(now);
            return;
        }

        session.Progress.Confirm(Double, Mark.Finish);
        if (!session.Options.Tracks(Triple)) ReportDouble();
        if (session.Options.Watches(Triple)) chain.Enter(Stage.Slashed, now);
        else Reset();
    }

    private void BeginAirDash(Tick now) {
        chain.Enter(Stage.AirDash, now);
        session.Progress.Confirm(Triple, Mark.MiddlePair);
    }

    internal void OnLanding() {
        if (chain.Stage is Stage.AirDash or Stage.Jumped) Interrupt();
    }

    internal void Expire(Tick now) {
        if (followUp.Active ? followUp.Expired(now) : chain.Expired(now, StepMs)) Interrupt();
    }

    internal void Interrupt() {
        if (!chain.Active) return;
        if (chain.Stage == Stage.Slashed && session.Options.Tracks(Double)) {
            if (session.Options.Tracks(Triple)) ReportDouble();
        }
        else {
            string? cue = chain.Stage switch {
                Stage.AirDash => "Dash forward in the air.",
                Stage.Final => "Slash sideways after the air dash.",
                Stage.Jumped => "Slash sideways as you jump.",
                Stage.Slashed => "Jump with the second slash.",
                _ => null
            };
            if (cue != null) session.Report(Triple, Verdict.Missed, cue);
        }
        Reset();
    }

    private void ReportDouble() =>
        session.Report(Double, "Both swings registered", new(Measure.Time(Metric.SecondSlash, secondDelay)));

    internal void Reset() {
        session.Progress.Cancel(SprintDash);
        session.Progress.Cancel(Double);
        session.Progress.Cancel(Triple);
        chain.Reset();
        secondDelay = null;
        followUp = default;
    }
}
