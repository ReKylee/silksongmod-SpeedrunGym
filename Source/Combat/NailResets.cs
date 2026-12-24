using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class NailResets(PracticeSession session) {
    private const Technique Key = Technique.NeedleReset;
    private const int Lifetime = 1500;
    private Pending<bool> openingSwing, dashRequest;
    private ActionWindow swing;
    private NailRecovery recovery;
    private bool lowJump;

    private bool StartedInAir => openingSwing.Value;
    internal Watch Waiting => swing.Waiting;
    internal bool WaitingForDash => openingSwing.Active && !swing.Active && !dashRequest.Active;

    internal void Observe(in ActionObservation observation) => swing.Observe(observation);

    internal void BeforeHero(Tick now, float cooldown, bool requested, bool spent) {
        if (swing.Active || !openingSwing.Active) return;
        recovery.Sample(now, cooldown);
        if (requested) dashRequest.Set(now, spent);
    }

    internal void OnJump() {
        if (swing.Active) return;
        lowJump = openingSwing.Active && !StartedInAir;
        session.Progress.Confirm(Key, Mark.Jump, lowJump ? 1 : 0);
    }

    internal void OnLanding() {
        if (!openingSwing.Active) session.Progress.Cancel(Key);
    }

    internal void OnDash(in DashObservation dash) {
        if (!dash.Airborne) {
            Reset();
            return;
        }
        BeginFollowUp(dash.Time, dash.Cooldown, dash.AttackQueued);
    }

    internal void OnCooldownReset(Tick now, float before) {
        BeginFollowUp(now, before, false);
        if (swing.Active) recovery.ConfirmReset();
    }

    private void BeginFollowUp(Tick now, float before, bool queued) {
        // ResetAttacksDash can run inside HeroDash. Both callbacks belong to the same window.
        if (swing.Active) {
            if (queued) swing.ObserveQueue(now, true);
            return;
        }
        if (!openingSwing.Recent(now, Lifetime)) return;
        recovery.Sample(now, before);
        swing.Begin(Control.Attack, now, new(false, queued), Lifetime);
        dashRequest.Clear();
        if (StartedInAir || lowJump) session.Progress.Confirm(Key, Mark.AirDash, StartedInAir ? 0 : 1);
        else session.Progress.Cancel(Key);
        session.Hint(Key, "Air dash registered. Waiting for the next swing.");
    }

    internal void OnSwing(in AttackObservation attack) {
        if (swing.Start is { } dash) Complete(dash, attack.Time);
        else if (dashRequest.Active) MissedDash();
        else session.Hint(Key, "Swing registered. Waiting for an air dash.");

        // The follow-up can be the first swing of the next reset.
        dashRequest.Clear();
        lowJump = false;
        swing = default;
        recovery = default;
        openingSwing.Set(attack.Time, attack.Airborne);
        recovery.Sample(attack.Time, attack.Cooldown);
        session.Progress.Confirm(Key, Mark.Attack, attack.Airborne ? 0 : 1);
    }

    private void Complete(Tick dash, Tick now) {
        if (now.Seconds >= dash.Seconds && recovery.Confirmed(now)) {
            if (StartedInAir || lowJump) session.Progress.Confirm(Key, Mark.Finish, StartedInAir ? 0 : 1);
            session.Report(Key, "Reset confirmed", new(Measure.Time(Metric.SecondSlash, swing.Delay(now))), compact: "Reset");
            return;
        }
        session.Progress.Cancel(Key);
        if (recovery.TooLate(dash))
            session.Report(Key, Verdict.Almost, "Dash sooner after the first attack.", compact: "Dash sooner");
        else
            session.Report(Key, Verdict.Observed, "Air dash between swings");
    }

    internal void Expire(Tick now) {
        if (!openingSwing.Active) return;
        if (dashRequest.Active) {
            if (dashRequest.Recent(now, Lifetime)) return;
            MissedDash();
        }
        else if (swing.Active) {
            if (!swing.Expired(now)) return;
            session.Report(Key, swing.Requested ? Verdict.Missed : Verdict.Almost,
                swing.Requested ? "Repress Attack after the dash." : "Attack again after the dash.",
                compact: "Attack again");
        }
        else if (openingSwing.Recent(now, Lifetime)) return;
        Reset();
    }

    private void MissedDash() {
        session.Progress.Cancel(Key);
        session.Report(Key, Verdict.Missed, dashRequest.Value
            ? "Land to refresh the air dash."
            : "Press Dash after the needle swing starts.",
            compact: dashRequest.Value ? "Land first" : "Swing first");
    }

    internal void Reset() {
        dashRequest.Clear();
        openingSwing.Clear();
        swing = default;
        recovery = default;
        lowJump = false;
        session.Progress.Cancel(Key);
        session.Hint(Key, null);
    }
}
