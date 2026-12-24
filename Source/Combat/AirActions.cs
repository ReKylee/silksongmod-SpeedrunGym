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
        if (dash.Airborne && !dash.Grounded && session.Watches(Bind)) {
            airDash = dash.Time;
            session.Confirm(Bind, Mark.Dash);
        }
        if (!session.Watches(Brew)) return;
        if (brew.Recent(dash.Time, 1200) && brew.Value == Mark.Burst) {
            session.Confirm(Brew, Mark.Finish);
            brew.Clear();
        }
        else {
            brew.Set(dash.Time, Mark.Dash);
            session.Confirm(Brew, Mark.Dash);
        }
    }

    internal void OnJump(Tick now) {
        if (!brew.Recent(now, 1200) || brew.Value != Mark.Dash) return;
        brew.Set(now, Mark.Jump);
        session.Confirm(Brew, Mark.Jump);
    }

    internal void OnBrew(Tick now, bool airborne) {
        if (!airborne) {
            CancelBrew();
            return;
        }
        brew.Set(now, Mark.Cast);
        session.Confirm(Brew, Mark.Cast);
    }

    internal void Burst(Tick now) {
        if (!brew.Recent(now, 1200) || brew.Value != Mark.Cast) return;
        session.Confirm(Brew, Mark.Burst);
        brew.Set(now, Mark.Burst);

        // Consumption is observable even if the player never leaves the room.
        session.Report(Brew, Verdict.Observed, "Airborne brew completed");
    }

    internal void Observe(Tick now, bool airborne, bool isBinding) {
        if (brew.Active && !brew.Recent(now, 1200)) CancelBrew();
        if (airDash is { } dash) {
            if (!airborne || !now.Within(dash, 1200)) OnLanding();
            else if (isBinding && !binding) {
                session.Confirm(Bind, Mark.Finish);
                session.Report(Bind, Verdict.Observed, "Air bind confirmed", new(Measure.Time(Metric.Duration, now - dash)));
                airDash = null;
            }
        }
        binding = isBinding;
    }

    private void CancelBrew() {
        session.Cancel(Brew);
        brew.Clear();
    }

    internal void OnLanding() {
        session.Cancel(Bind);
        airDash = null;
    }

    internal void Reset() {
        airDash = null;
        brew.Clear();
        binding = false;
    }
}
