using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class NailResets(PracticeSession session) {
    private const Technique Reset = Technique.NeedleReset;
    private NailRecovery recovery;
    private Pending<bool> dashRequest;
    private bool lowJump;

    internal ref FollowUp Swing => ref recovery.Swing;
    internal bool WaitingForDash => recovery.Open && !dashRequest.Active;

    internal void BeforeHero(Tick now, float cooldown, bool requested, bool spent) {
        recovery.Sample(now, cooldown);
        if (requested) dashRequest.Set(now, spent);
    }

    internal void OnJump() {
        if (!recovery.Open || recovery.StartedInAir) session.Confirm(Reset, Mark.Jump, 0);
        else {
            lowJump = true;
            session.Confirm(Reset, Mark.Jump, 1);
        }
    }

    internal void OnDash(in DashObservation dash) {
        if (!dash.Airborne) {
            Cancel();
            return;
        }
        if (recovery.AirDash(dash.Time, dash.Cooldown, dash.AttackQueued)) ConfirmDash();
    }

    internal void OnCooldownReset(Tick now, float before) {
        bool waiting = Swing.Active;
        recovery.CooldownReset(now, before);
        if (!waiting && Swing.Active) ConfirmDash();
    }

    private void ConfirmDash() {
        dashRequest.Clear();
        if (recovery.StartedInAir || lowJump) session.Confirm(Reset, Mark.AirDash, recovery.StartedInAir ? 0 : 1);
        else session.Cancel(Reset);
        session.Hint(Reset, "Air dash registered. Waiting for the next swing.");
    }

    internal void OnSwing(in AttackObservation attack) {
        if (Swing.Active) Finish(attack.Time);
        else if (dashRequest.Active) MissedDash();
        else session.Hint(Reset, "Swing registered. Waiting for an air dash.");

        // The follow-up can be the first swing of the next reset.
        dashRequest.Clear();
        lowJump = false;
        recovery.Start(attack.Time, attack.Airborne);
        recovery.Sample(attack.Time, attack.Cooldown);
        session.Confirm(Reset, Mark.Attack, attack.Airborne ? 0 : 1);
    }

    private void Finish(Tick now) {
        if (recovery.Confirmed(now)) {
            if (recovery.StartedInAir || lowJump) session.Confirm(Reset, Mark.Finish, recovery.StartedInAir ? 0 : 1);
            session.Timing(Reset, "Reset confirmed", Measure.Time(Metric.SecondSlash, Swing.Delay(now)), compact: "Reset");
        }
        else {
            session.Cancel(Reset);
            if (recovery.TooLate)
                session.Report(Reset, Verdict.Almost, "Dash sooner after the first attack.", compact: "Dash sooner");
            else
                session.Report(Reset, Verdict.Observed, "Air dash between swings");
        }
    }

    internal void Expire(Tick now) {
        if (dashRequest.Active) {
            if (dashRequest.Recent(now, 1500)) return;
            MissedDash();
        }
        else if (!recovery.Expired(now)) return;
        else if (Swing.Active) {
            session.Report(Reset, Swing.Requested ? Verdict.Missed : Verdict.Almost,
                Swing.Requested ? "Repress Attack after the dash." : "Attack again after the dash.",
                compact: "Attack again");
        }
        Cancel();
    }

    private void MissedDash() {
        session.Cancel(Reset);
        session.Report(Reset, Verdict.Missed, dashRequest.Value
            ? "Land to refresh the air dash."
            : "Press Dash after the needle swing starts.",
            compact: dashRequest.Value ? "Land first" : "Swing first");
    }

    internal void Clear() {
        dashRequest.Clear();
        recovery.Clear();
        lowJump = false;
    }

    internal void Cancel() {
        Clear();
        session.Cancel(Reset);
        session.Hint(Reset, null);
    }
}
