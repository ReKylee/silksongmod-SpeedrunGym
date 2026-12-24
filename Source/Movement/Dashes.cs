using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

internal sealed class DashPractice(PracticeSession session) {
    private const int Lifetime = 1500;
    private const int Recovery = 400;
    private const Technique Jump = Technique.JumpDash;
    private const Technique Pogo = Technique.PogoDash;
    private const Technique Entry = Technique.TransitionDash;

    private ActionWindow jump, dive, sprint, entry;
    private Interval? pogoDelay;
    private Tick? landed;
    private bool sprintHeld;
    private bool wasSprinting;
    private bool carriedSprint;
    private bool carriedDash;
    private bool enteredGround;
    private int jumpVariant;

    internal bool AwaitingAttack => dive.Active && !sprint.Active;
    internal Watch Waiting => jump.Waiting | entry.Waiting | (sprint.Active ? sprint.Waiting : dive.Waiting);
    internal bool Jumping => jump.Active;
    internal bool OnEntry => entry.Active;

    internal void Configure() {
        if (!session.Options.Watches(Jump)) InterruptJump();
        if (!session.Options.Watches(Pogo)) ResetPogo();
        if (!session.Options.Watches(Entry)) CancelEntry();
    }

    internal void Launch(Tick now, ActionSample dash, bool jumpPressed) {
        ResetJump();
        jumpVariant = jumpPressed && dash.Pressed ? 1 : 0;
        jump.Begin(Control.Dash, now, dash, Lifetime);
        if (jumpVariant == 0) session.Progress.Confirm(Jump, Mark.Jump);
    }

    internal void SprintLaunch(Tick now, ButtonState dash, ActionSample opener) {
        ResetJump();
        sprintHeld = dash.Held;
        dive.Begin(Control.Attack, now, opener, Lifetime);
        session.Progress.Confirm(Pogo, Mark.Sprint);
        session.Progress.Confirm(Pogo, Mark.Jump);
        if (dash.Released) session.Progress.Confirm(Pogo, Mark.ReleaseDash);
    }

    internal void Enter(Tick now, bool fromSprint, bool dashing) {
        carriedSprint = fromSprint;
        carriedDash = dashing;
        enteredGround = false;
        entry.Begin(Control.Dash, now, timeoutMs: Lifetime);
        if (fromSprint) session.Progress.Confirm(Entry, Mark.Sprint);
        session.Progress.Confirm(Entry, Mark.Gate);
    }

    internal void ObserveRelease() {
        if (entry.Active) {
            carriedSprint = false;
            session.Progress.Confirm(Entry, Mark.ReleaseDash);
        }
        if (AwaitingAttack) session.Progress.Confirm(Pogo, Mark.ReleaseDash);
    }

    internal void Observe(in ActionObservation observation, bool held) {
        if (observation.Control == Control.Attack) {
            if (!AwaitingAttack) return;
            if (observation.Sample is { Requested: true }) sprintHeld = held;
            dive.Observe(observation);
            return;
        }
        jump.Observe(observation);
        sprint.Observe(observation);
        entry.Observe(observation);
    }

    internal void Downspike(Tick now, bool held, bool queued) {
        if (!AwaitingAttack || dive.Expired(now)) return;
        pogoDelay = dive.Delay(now);
        sprint.Begin(Control.Dash, now, new(false, queued, held), Lifetime);
        session.Progress.Confirm(Pogo, Mark.DownAttack);
    }

    internal void InterruptJump() {
        if (!jump.Active) return;
        jump = default;
        session.Progress.Cancel(Jump);
    }

    internal void OnDash(in DashObservation dash, bool claimed, bool dashing) {
        var now = dash.Time;
        if (sprint.Active) FinishPogo(now, sprint.Delay(now));
        if (entry.Active && dashing && dash.Grounded && !dash.AirDash) FinishEntry(now);
        if (!jump.Active) return;
        if (claimed) InterruptJump();
        else if (dash.Grounded) jump.DiscardCapture();
        else if (!jump.Expired(now)) {
            session.Progress.Confirm(Jump, Mark.Finish, jumpVariant);
            session.Report(Jump, "Jump dash confirmed", new(Measure.Time(Metric.Dash, jump.Delay(now))));
            jump = default;
        }
    }

    internal void OnLanding(Tick now) {
        // Only the dash after a downspike is allowed to carry over a landing.
        if (sprint.Active) landed ??= now;
        else if (dive.Active) MissPogo();
        EndJump();
    }

    private void EndJump() {
        if (!jump.Active) return;
        if (jump.Requested) session.Report(Jump, Verdict.Missed, "Press Jump and Dash together.");
        InterruptJump();
    }

    internal void FinishFrame(Tick now, bool grounded, bool sprinting, bool spiking) {
        if (grounded && (jump.Active || dive.Active && !landed.HasValue)) OnLanding(now);
        else if (jump.Expired(now)) EndJump();
        if (sprint.Active && sprinting && !wasSprinting && !spiking)
            FinishPogo(now, sprint.LiveDelay(now));
        wasSprinting = sprinting;
        if (dive.Active && PogoExpired(now)) MissPogo();
    }

    private void MissPogo() {
        if (sprint.Active) {
            if (sprint.Requested) session.Report(Pogo, Verdict.Missed, "Repress Sprint as the pogo finishes.");
        }
        else if (dive.Requested) {
            session.Report(Pogo, Verdict.Missed, sprintHeld
                ? "Release Sprint before the down attack." : "Press Down and Attack sooner.");
        }
        ResetPogo();
    }

    private bool PogoExpired(Tick now) => dive.Expired(now) || landed.HasValue && !now.Within(landed, Recovery);

    private void FinishPogo(Tick now, Interval? delay) {
        if (PogoExpired(now)) return;
        session.Progress.Confirm(Pogo, Mark.Finish);
        session.Report(Pogo, "Pogo dash chained", new(Measure.Time(Metric.Pogo, pogoDelay), Measure.Time(Metric.Dash, delay)));
        ResetPogo();
    }

    private void ResetPogo() {
        if (dive.Active) session.Progress.Cancel(Pogo);
        dive = sprint = default;
        landed = null;
        pogoDelay = null;
    }

    internal void ObserveEntry(Tick now, bool grounded, bool dashing, bool heldSprint, bool interrupted) {
        if (interrupted || enteredGround && !grounded || entry.Expired(now)) {
            CancelEntry();
            return;
        }
        enteredGround = grounded;
        if (!dashing) carriedDash = false;
        else if (grounded && !carriedDash) {
            FinishEntry(now);
            return;
        }
        if (entry.LiveDelay(now) is not { Milliseconds: > Recovery }) return;
        if (carriedSprint && heldSprint) session.Report(Entry, Verdict.Missed, "Release Sprint in the doorway, then dash.");
        CancelEntry();
    }

    private void CancelEntry() {
        session.Progress.Cancel(Entry);
        entry = default;
    }

    private void FinishEntry(Tick now) {
        if (entry.Expired(now) || entry.Delay(now) is { Milliseconds: > Recovery }) {
            CancelEntry();
            return;
        }
        session.Progress.Confirm(Entry, Mark.Finish);
        session.Report(Entry, "Dashed on entry", new(Measure.Time(Metric.Dash, entry.Delay(now))));
        entry = default;
    }

    internal void ResetJump() {
        InterruptJump();
        ResetPogo();
    }

    internal void Reset() {
        ResetJump();
        CancelEntry();
        wasSprinting = false;
    }
}
