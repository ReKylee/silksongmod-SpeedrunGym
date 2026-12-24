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

    internal FollowUp Dash;
    internal FollowUp Slash;
    internal bool Active => Dash.Active || pogo.Active;
    internal bool NeedsDash => Dash.Active && !hitEnemy && session.Watches(Travel);
    internal bool WatchesPogo => session.Watches(Through) || session.Watches(Pogo) || session.Watches(Glide);
    internal bool WatchesClawline => session.Watches(Through) || session.Watches(Clawline) || session.Watches(Travel);

    internal void OnJump() => ConfirmPogo(Mark.Jump);

    internal void OnDownAttack(Tick now) {
        if (Slash.Active) WrongDirection();
        EndClawline();
        if (!pogo.Active || pogo.At.Frame != now.Frame) pogo.Clear();
        ConfirmPogo(Mark.DownAttack);
    }

    private void ConfirmPogo(Mark mark) {
        session.Confirm(Glide, mark);
        session.Confirm(Pogo, mark);
        session.Confirm(Through, mark, 0);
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
        Dash.Begin(Control.Dash, now);
        ConfirmClawline();
    }

    private void ConfirmClawline() {
        session.Confirm(Travel, Mark.Clawline);
        session.Confirm(Clawline, Mark.Clawline);
        session.Confirm(Through, Mark.Clawline, 1);
    }

    internal void OnObstacle() {
        target = Target.Obstacle;
        hitEnemy = protectedAtHit = false;
    }

    internal void OnIdle() => target = Target.Unknown;

    internal void OnEnemyBounce(bool protection) {
        if (!Dash.Active || target == Target.Obstacle || !Protected(protection)) return;
        hitEnemy = protectedAtHit = true;
        session.Confirm(Through, Mark.Contact, 1);
    }

    // Hook recoil can use the same bounce as a pogo. It reopens the dash window.
    internal bool IsClawlineRecoil(bool harpoon) => harpoon || target != Target.Unknown;

    internal void OnRecoil(Tick now, bool protection) {
        CancelSlash();
        EndPogo();
        hitEnemy = target != Target.Obstacle;
        protectedAtHit = Protected(protection);
        if (!Dash.Active) ConfirmClawline();
        Dash.Begin(Control.Dash, now);
        if (hitEnemy) session.Confirm(Through, Mark.Contact, 1);
    }

    private bool Protected(bool invulnerable) => invulnerable || target == Target.Enemy;

    internal bool OnDash(in DashObservation dash, bool protection, bool canAttack) {
        CancelSlash();
        if (Dash.Active) {
            if (dash.Downward) BeginSlash(Clawline, dash, canAttack);
            else if (hitEnemy) CheckProtection(1, protectedAtHit, Protected(protection));
            else {
                session.Confirm(Travel, Mark.Finish);
                session.Timing(Travel, "Clawline dash confirmed", Measure.Time(Metric.Dash, Dash.Delay(dash.Time)));
            }
            EndClawline();
        }
        else if (pogo.Recent(dash.Time, 1200)) {
            if (dash.Downward) {
                session.Confirm(Glide, Mark.Dash);
                session.Confirm(Glide, Mark.Finish);
                session.Report(Glide, Verdict.Observed, "Down dash after pogo",
                    new(Measure.Time(Metric.Duration, dash.Time - pogo.At)));
            }
            else {
                CheckProtection(0, pogo.Value, protection);
                BeginSlash(Pogo, dash, false);
            }
            pogo.Clear();
            session.Cancel(Glide);
            if (!Slash.Active) session.Cancel(Pogo);
            session.Cancel(Through);
        }
        return Slash.Active && session.Tracks(followUp);
    }

    private void BeginSlash(Technique technique, in DashObservation dash, bool available) {
        if (!session.Watches(technique)) return;
        followUp = technique;
        dashFacingRight = dash.FacingRight;
        Slash.Begin(Control.Attack, dash.Time, available: available, queued: dash.AttackQueued);
        session.Confirm(technique, Mark.Dash);
    }

    private void CheckProtection(int variant, bool atHit, bool atDash) {
        session.Confirm(Through, Mark.Finish, variant);
        if (atDash) session.Report(Through, Verdict.Good, variant == 0 ? "Protected pogo dash" : "Protected Clawline dash");
        else if (atHit) session.Report(Through, Verdict.Almost, "Dash sooner after the hit.", compact: "Dash sooner");
        else session.Report(Through, Verdict.Observed, "No hit protection recorded");
    }

    internal void OnSwing(in AttackObservation swing) {
        if (!Slash.Active) return;
        if (swing.Direction != Swing.Side) {
            WrongDirection();
            return;
        }

        bool turned = swing.FacingRight != dashFacingRight;
        int variant = followUp == Pogo ? (turned ? 0 : 1) : -1;
        session.Confirm(followUp, Mark.Finish, variant);
        session.Timing(followUp, followUp == Clawline ? "Clawline combo confirmed"
            : turned ? "Turnaround slash" : "Forward slash", Measure.Time(Metric.Slash, Slash.Delay(swing.Time)));
        Slash = default;
    }

    internal void Expire(Tick now) {
        if (pogo.Active && !pogo.Recent(now, 1200)) EndPogo();
        if (Dash.Expired(now)) EndClawline();
        if (Slash.Expired(now)) CancelSlash();
    }

    internal void EndPogo() {
        if (!pogo.Active) return;
        pogo.Clear();
        session.Cancel(Glide);
        session.Cancel(Through);
        session.Cancel(Pogo);
    }

    internal void EndClawline() {
        target = Target.Unknown;
        if (!Dash.Active) return;
        Dash = default;
        session.Cancel(Travel);
        session.Cancel(Through);
        if (!Slash.Active) session.Cancel(Clawline);
    }

    private void WrongDirection() {
        session.Report(followUp, Verdict.Almost, "Slash horizontally after the dash.", compact: "Slash sideways");
        CancelSlash();
    }

    internal void CancelSlash() {
        if (!Slash.Active) return;
        session.Cancel(followUp);
        Slash = default;
    }

    internal void Reset() {
        EndPogo();
        EndClawline();
        CancelSlash();
    }
}
