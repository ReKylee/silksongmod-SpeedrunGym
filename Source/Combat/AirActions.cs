using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class AirActions(PracticeSession session) {
    private const Technique Bind = Technique.DashBind;
    private const Technique Brew = Technique.BrewMovement;
    private Pending<Mark> brew;
    private Tick? airDash;
    private bool binding;

    internal void OnDash(in DashObservation dash) {
        if (dash.Downward) return;
        if (dash.Airborne && !dash.Grounded && session.Options.Watches(Bind)) {
            airDash = dash.Time;
            session.Progress.Confirm(Bind, Mark.Dash);
        }
        if (!session.Options.Watches(Brew)) return;
        if (brew.Recent(dash.Time, 1200) && brew.Value == Mark.Burst) {
            session.Progress.Confirm(Brew, Mark.Finish);
            brew.Clear();
        }
        else {
            brew.Set(dash.Time, Mark.Dash);
            session.Progress.Confirm(Brew, Mark.Dash);
        }
    }

    internal void OnJump(Tick now) {
        if (!brew.Recent(now, 1200) || brew.Value != Mark.Dash) return;
        brew.Set(now, Mark.Jump);
        session.Progress.Confirm(Brew, Mark.Jump);
    }

    internal void OnBrew(Tick now, bool airborne) {
        if (!airborne) {
            CancelBrew();
            return;
        }
        brew.Set(now, Mark.Cast);
        session.Progress.Confirm(Brew, Mark.Cast);
    }

    internal void Burst(Tick now, bool airborne) {
        if (!airborne) {
            CancelBrew();
            return;
        }
        if (!brew.Recent(now, 1200) || brew.Value != Mark.Cast) return;
        session.Progress.Confirm(Brew, Mark.Burst);
        brew.Set(now, Mark.Burst);

        // Consumption is observable even if the player never leaves the room.
        session.Report(Brew, Verdict.Observed, "Airborne brew completed");
    }

    internal void Observe(Tick now, bool airborne, bool isBinding) {
        if (brew.Active && !brew.Recent(now, 1200)) CancelBrew();
        if (airDash is { } dash) {
            if (!airborne || !now.Within(dash, 1200)) CancelBind();
            else if (isBinding && !binding) {
                session.Progress.Confirm(Bind, Mark.Finish);
                session.Report(Bind, Verdict.Observed, "Air bind confirmed", new(Measure.Time(Metric.Duration, now - dash)));
                airDash = null;
            }
        }
        binding = isBinding;
    }

    private void CancelBrew() {
        session.Progress.Cancel(Brew);
        brew.Clear();
    }

    private void CancelBind() {
        session.Progress.Cancel(Bind);
        airDash = null;
    }

    internal void OnLanding() {
        CancelBind();
        if (brew.Value is Mark.Cast or Mark.Jump) CancelBrew();
    }

    internal void Reset() {
        CancelBind();
        CancelBrew();
        binding = false;
    }
}
