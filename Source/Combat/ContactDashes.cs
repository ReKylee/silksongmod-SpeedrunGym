using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class ContactDashes(PracticeSession session) {
    private const Technique Through = Technique.PogoDashThrough;
    private const Technique Glide = Technique.DownDashGlide;
    private const Technique Travel = Technique.ClawlineDash;
    private const Technique Clawline = Technique.ClawlineCombo;
    private const Technique Pogo = Technique.PogoDashSlash;

    private enum Target { Unknown, Enemy, Obstacle }
    private Target target;
    private bool hitEnemy;
    private bool protectedAtHit;
    private Pending<bool> pogo;
    private Technique followUp;
    private bool dashFacingRight;

    private ActionWindow clawlineDash, slash;
    internal bool Active => clawlineDash.Active || pogo.Active;
    internal bool CanStartCombo => clawlineDash.Active && session.Options.Watches(Clawline);
    internal Watch Waiting => slash.Waiting |
        (clawlineDash.Active && !hitEnemy && session.Options.Watches(Travel) ? Watch.Dash : Watch.None);
    internal bool WatchesPogo => session.Options.Watches(Through) || session.Options.Watches(Pogo) || session.Options.Watches(Glide);
    internal bool WatchesClawline => session.Options.Watches(Through) || session.Options.Watches(Clawline) || session.Options.Watches(Travel);

    internal void Observe(in ActionObservation observation) {
        if (observation.Control == Control.Attack) slash.Observe(observation);
        else clawlineDash.Observe(observation);
    }

    internal void OnJump() => ConfirmPogo(Mark.Jump);

    internal void OnDownAttack(Tick now) {
        if (slash.Active) WrongDirection();
        EndClawline();
        if (pogo.Active && pogo.At.Frame != now.Frame) EndPogo();
        ConfirmPogo(Mark.DownAttack);
    }

    private void ConfirmPogo(Mark mark) {
        session.Progress.Confirm(Glide, mark);
        session.Progress.Confirm(Pogo, mark);
        session.Progress.Confirm(Through, mark, 0);
    }

    internal void OnPogo(Tick now, bool protection) {
        if (pogo.Active && pogo.At.Frame == now.Frame) return;
        CancelSlash();
        EndClawline();
        pogo.Set(now, protection);
        ConfirmPogo(Mark.Contact);
    }

    internal void OnClawline(Tick now, bool direct, bool measure) {
        CancelSlash();
        EndPogo();
        target = direct ? Target.Enemy : Target.Unknown;
        hitEnemy = protectedAtHit = false;
        if (!measure) return;
        clawlineDash.Begin(Control.Dash, now);
        ConfirmClawline();
    }

    private void ConfirmClawline() {
        session.Progress.Confirm(Travel, Mark.Clawline);
        session.Progress.Confirm(Clawline, Mark.Clawline);
        session.Progress.Confirm(Through, Mark.Clawline, 1);
    }

    internal void OnObstacle() {
        target = Target.Obstacle;
        hitEnemy = protectedAtHit = false;
    }

    internal void OnIdle() => target = Target.Unknown;

    internal void OnEnemyBounce(bool protection) {
        if (!clawlineDash.Active || target == Target.Obstacle) return;
        hitEnemy = true;
        protectedAtHit |= protection;
        session.Progress.Confirm(Through, Mark.Contact, 1);
    }

    // Hook recoil can use the same bounce as a pogo. It reopens the dash window.
    internal bool IsClawlineRecoil(bool harpoon) => harpoon || target != Target.Unknown;

    internal void OnRecoil(Tick now, bool protection) {
        CancelSlash();
        EndPogo();
        hitEnemy = target != Target.Obstacle;
        protectedAtHit |= protection;
        if (!clawlineDash.Active) ConfirmClawline();
        clawlineDash.Begin(Control.Dash, now);
        if (hitEnemy) session.Progress.Confirm(Through, Mark.Contact, 1);
    }

    internal bool OnDash(in DashObservation dash, bool protection, bool canAttack) {
        CancelSlash();
        if (clawlineDash.Active) {
            if (dash.Downward) BeginSlash(Clawline, dash, canAttack);
            else if (hitEnemy) CheckProtection(1, protectedAtHit, protection);
            else {
                session.Progress.Confirm(Travel, Mark.Finish);
                session.Report(Travel, "Clawline dash confirmed", new(Measure.Time(Metric.Dash, clawlineDash.Delay(dash.Time))));
            }
            EndClawline();
        }
        else if (pogo.Recent(dash.Time, 1200)) {
            if (dash.Downward) {
                session.Progress.Confirm(Glide, Mark.Dash);
                session.Progress.Confirm(Glide, Mark.Finish);
                session.Report(Glide, Verdict.Observed, "Down dash after pogo",
                    new(Measure.Time(Metric.Duration, dash.Time - pogo.At)));
            }
            else {
                CheckProtection(0, pogo.Value, protection);
                BeginSlash(Pogo, dash, false);
            }
            EndPogo();
        }
        return slash.Active && session.Options.Tracks(followUp);
    }

    private void BeginSlash(Technique technique, in DashObservation dash, bool available) {
        if (!session.Options.Watches(technique)) return;
        followUp = technique;
        dashFacingRight = dash.FacingRight;
        slash.Begin(Control.Attack, dash.Time, new(available, dash.AttackQueued));
        session.Progress.Confirm(technique, Mark.Dash);
    }

    private void CheckProtection(int variant, bool atHit, bool atDash) {
        session.Progress.Confirm(Through, Mark.Finish, variant);
        if (atDash) session.Report(Through, Verdict.Good, variant == 0 ? "Protected pogo dash" : "Protected Clawline dash");
        else if (atHit) session.Report(Through, Verdict.Almost, "Dash sooner after the hit.", compact: "Dash sooner");
        else session.Report(Through, Verdict.Observed, "No hit protection recorded");
    }

    internal void OnSwing(in AttackObservation swing) {
        if (!slash.Active) return;
        if (swing.Direction != Swing.Side) {
            WrongDirection();
            return;
        }

        bool turned = swing.FacingRight != dashFacingRight;
        int variant = followUp == Pogo ? (turned ? 0 : 1) : -1;
        session.Progress.Confirm(followUp, Mark.Finish, variant);
        session.Report(followUp, followUp == Clawline ? "Clawline combo confirmed"
            : turned ? "Turnaround slash" : "Forward slash", new(Measure.Time(Metric.Slash, slash.Delay(swing.Time))));
        slash = default;
    }

    internal void Expire(Tick now) {
        if (pogo.Active && !pogo.Recent(now, 1200)) EndPogo();
        if (clawlineDash.Expired(now)) EndClawline();
        if (slash.Expired(now)) CancelSlash();
    }

    internal void EndPogo() {
        pogo.Clear();
        session.Progress.Cancel(Glide);
        if (!clawlineDash.Active) session.Progress.Cancel(Through);
        if (!slash.Active) session.Progress.Cancel(Pogo);
    }

    internal void EndClawline() {
        target = Target.Unknown;
        hitEnemy = protectedAtHit = false;
        if (!clawlineDash.Active) return;
        clawlineDash = default;
        session.Progress.Cancel(Travel);
        session.Progress.Cancel(Through);
        if (!slash.Active) session.Progress.Cancel(Clawline);
    }

    private void WrongDirection() {
        session.Report(followUp, Verdict.Almost, "Slash horizontally after the dash.", compact: "Slash sideways");
        CancelSlash();
    }

    internal void CancelSlash() {
        if (!slash.Active) return;
        session.Progress.Cancel(followUp);
        slash = default;
    }

    internal void Reset() {
        EndPogo();
        EndClawline();
        CancelSlash();
    }
}
