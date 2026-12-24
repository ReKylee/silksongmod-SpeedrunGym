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

    private FollowUp jump, dive, sprint, entry;
    private Interval? pogoDelay;
    private Tick? landed;
    private bool sprintHeld;
    private bool wasSprinting;
    private bool carriedSprint;
    private bool carriedDash;
    private bool enteredGround;
    private int jumpVariant;

    internal bool AwaitingAttack => dive.Active && !sprint.Active;
    internal bool WaitingForDash => jump.Active || sprint.Active || entry.Active;
    internal bool OnEntry => entry.Active;

    internal void Configure() {
        if (!session.Watches(Jump)) jump = default;
        if (!session.Watches(Pogo)) ClearPogo();
        if (!session.Watches(Entry)) entry = default;
    }

    internal void Launch(Tick now, ActionSample dash, bool jumpPressed) {
        jumpVariant = jumpPressed && dash.Pressed ? 1 : -1;
        jump.Begin(Control.Dash, now, Lifetime, dash.Available, dash.Queued, dash.Pressed);
        if (jumpVariant != 1) session.Confirm(Jump, Mark.Jump);
    }

    internal void SprintLaunch(Tick now, ButtonState dash, ActionSample opener) {
        ClearPogo();
        sprintHeld = dash.Held;
        dive.Begin(Control.Attack, now, Lifetime, queued: opener.Queued, requested: opener.Pressed);
        session.Confirm(Pogo, Mark.Sprint);
        session.Confirm(Pogo, Mark.Jump);
        if (dash.Released) session.Confirm(Pogo, Mark.ReleaseDash);
    }

    internal void Enter(Tick now, bool fromSprint, bool dashing) {
        carriedSprint = fromSprint;
        carriedDash = dashing;
        enteredGround = false;
        entry.Begin(Control.Dash, now, Lifetime);
        if (fromSprint) session.Confirm(Entry, Mark.Sprint);
        session.Confirm(Entry, Mark.Gate);
    }

    internal void ObserveRelease() {
        if (entry.Active) {
            carriedSprint = false;
            session.Confirm(Entry, Mark.ReleaseDash);
        }
        if (AwaitingAttack) session.Confirm(Pogo, Mark.ReleaseDash);
    }

    internal void ObserveAttack(Tick now, ActionSample attack, bool held) {
        if (attack.Requested) sprintHeld = held;
        dive.Observe(now, Control.Attack, attack);
    }

    internal void ObserveDash(Tick now, ActionSample dash) {
        if (jump.Active && jumpVariant < 0 && dash.Pressed && jump.Start?.Frame < now.Frame) jumpVariant = 0;
        jump.Observe(now, Control.Dash, dash);
        sprint.Observe(now, Control.Dash, dash);
        entry.Observe(now, Control.Dash, dash);
    }

    internal void BeforeAction(Tick now, Control control) {
        dive.BeforeAction(now, control);
        jump.BeforeAction(now, control);
        sprint.BeforeAction(now, control);
        entry.BeforeAction(now, control);
    }

    internal void Downspike(Tick now, bool held, bool queued) {
        if (!AwaitingAttack || dive.Expired(now)) return;
        pogoDelay = dive.Delay(now);
        sprint.Begin(Control.Dash, now, Lifetime, queued: queued, requested: held);
        session.Confirm(Pogo, Mark.DownAttack);
    }

    internal void InterruptJump() {
        if (!jump.Active) return;
        jump = default;
        session.Cancel(Jump);
    }

    internal void OnDash(in DashObservation dash, bool claimed, bool dashing) {
        var now = dash.Time;
        if (sprint.Active) FinishPogo(now, sprint.Delay(now));
        if (entry.Active && dashing && dash.Grounded && !dash.AirDash) FinishEntry(now);
        if (!jump.Active) return;
        if (claimed) InterruptJump();
        else if (dash.Grounded) jump.DiscardCapture();
        else if (!jump.Expired(now)) {
            if (jumpVariant >= 0) session.Confirm(Jump, Mark.Finish, jumpVariant);
            session.Timing(Jump, "Jump dash confirmed", Measure.Time(Metric.Dash, jump.Delay(now)));
            jump = default;
        }
    }

    internal void OnLanding(Tick now) {
        if (dive.Active) landed ??= now;
        EndJump();
    }

    private void EndJump() {
        if (!jump.Active) return;
        if (jump.Requested) session.Report(Jump, Verdict.Missed, "Press Jump and Dash together.");
        InterruptJump();
    }

    internal void FinishFrame(Tick now, bool grounded, bool sprinting, bool spiking) {
        if (jump.Expired(now) || grounded) EndJump();
        if (sprint.Active && sprinting && !wasSprinting && !spiking)
            FinishPogo(now, sprint.LiveDelay(now));
        wasSprinting = sprinting;
        if (!dive.Active) return;
        if (grounded) landed ??= now;
        else landed = null;
        if (!PogoExpired(now)) return;
        if (sprint.Active) {
            if (sprint.Requested) session.Report(Pogo, Verdict.Missed, "Repress Sprint as the pogo finishes.");
        }
        else if (dive.Requested) {
            session.Report(Pogo, Verdict.Missed, sprintHeld
                ? "Release Sprint before the down attack." : "Press Down and Attack sooner.");
        }
        session.Cancel(Pogo);
        ClearPogo();
    }

    private bool PogoExpired(Tick now) => dive.Expired(now) || landed.HasValue && !now.Within(landed, Recovery);

    private void FinishPogo(Tick now, Interval? delay) {
        if (PogoExpired(now)) return;
        session.Confirm(Pogo, Mark.Finish);
        session.Timing(Pogo, "Pogo dash chained", Measure.Time(Metric.Pogo, pogoDelay), Measure.Time(Metric.Dash, delay));
        ClearPogo();
    }

    private void ClearPogo() {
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
        session.Cancel(Entry);
        entry = default;
    }

    private void FinishEntry(Tick now) {
        if (entry.Expired(now) || entry.Delay(now) is { Milliseconds: > Recovery }) {
            CancelEntry();
            return;
        }
        session.Confirm(Entry, Mark.Finish);
        session.Timing(Entry, "Dashed on entry", Measure.Time(Metric.Dash, entry.Delay(now)));
        entry = default;
    }

    internal void Reset() {
        jump = entry = default;
        ClearPogo();
        wasSprinting = false;
    }
}
