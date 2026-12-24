using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class Circlet(PracticeSession session) {
    private const int ReopenMs = 1200;
    private const Technique Pogo = Technique.SawtoothPogo;
    private const Technique Turn = Technique.SawtoothTurnaround;
    private const Technique Repeat = Technique.SawtoothRetrigger;
    private const Technique Float = Technique.SawtoothFloat;
    private const Technique DoubleJump = Technique.SawtoothDoubleJump;

    private sealed class Slash {
        internal readonly TargetHits Hits = new();
        internal Technique Trigger;
        internal Tick Start;
        internal Tick? PogoStart;
        internal Interval? Reopen;
        internal bool FacingRight;
        internal bool Turned;
        internal bool Swung;
    }

    private Slash current = new();
    private Slash checking = new();
    private Tick? lastDownAttack, lastEnd, blockedAt;
    private bool released;
    private bool airborne;

    internal void OnJump() {
        airborne = true;
        session.Progress.Confirm(DoubleJump, Mark.Jump);
        session.Progress.Confirm(Pogo, Mark.Jump);
        session.Progress.Confirm(Turn, Mark.Jump);
    }

    internal void OnLanding() {
        airborne = false;
        session.Progress.Cancel(DoubleJump);
        session.Progress.Cancel(Pogo);
        session.Progress.Cancel(Turn);
        CancelRepeat();
    }

    internal void Expire(Tick now) {
        if (lastEnd.HasValue && !now.Within(lastEnd, ReopenMs)) CancelRepeat();
    }

    private void CancelRepeat() {
        released = false;
        lastEnd = null;
        session.Progress.Cancel(Repeat);
    }

    internal void JumpReleased(Tick now, bool active, bool pending) {
        if (airborne) session.Progress.Confirm(DoubleJump, Mark.ReleaseJump);
        bool floating = active && current.Trigger == Float || pending && checking.Trigger == Float;
        if (!floating && !now.Within(lastEnd, ReopenMs)) return;
        released = true;
        session.Progress.Confirm(Repeat, Mark.ReleaseJump);
        if (lastEnd.HasValue) session.Progress.Confirm(Repeat, Mark.Ready);
    }

    internal void Begin(Tick now, bool doubleJump, bool facingRight) {
        checking.Hits.Clear();
        checking.Start = now;
        checking.Trigger = doubleJump ? DoubleJump : Float;
        checking.FacingRight = facingRight;
        checking.Turned = checking.Swung = false;
        checking.PogoStart = null;
        checking.Reopen = !doubleJump && now.Within(lastEnd, ReopenMs) ? now - lastEnd : null;
        lastEnd = null;
        released = false;

        session.Progress.Confirm(checking.Trigger, doubleJump ? Mark.DoubleJump : Mark.Effect);
        if (!doubleJump) {
            session.Progress.Confirm(Turn, Mark.Effect);
            session.Progress.Confirm(Pogo, Mark.Effect);
        }
        if (doubleJump) session.Progress.Cancel(Repeat);
        else if (!checking.Reopen.HasValue) session.Progress.Confirm(Repeat, Mark.Effect);
        if (lastDownAttack?.Frame == now.Frame) DownAttack(checking, now);
    }

    internal void Activate() => (current, checking) = (checking, current);

    internal void Rejected(bool blocked) {
        if (blocked && checking.Trigger == Float) blockedAt = checking.Start;
        // The cooldown check happens after the first possible damage callback.
        if (checking.Hits.CircletDamage > 0 || checking.Hits.PogoDamage) Complete(checking);
        else {
            session.Progress.Cancel(checking.Trigger);
            session.Progress.Cancel(Pogo);
            session.Progress.Cancel(Turn);
            session.Progress.Cancel(Repeat);
        }
    }

    internal void BlockerEnded(Tick now, bool measured) {
        if (blockedAt is not { } attempted) return;
        session.Progress.Cancel(Repeat);
        session.Report(Repeat, Verdict.Almost, "Wait for the previous slash to end.",
            new(Measure.Time(Metric.Gap, measured ? attempted - now : null)));
        blockedAt = null;
    }

    internal void End(Tick now, bool ended) {
        Complete(current);
        lastEnd = ended && current.Trigger == Float ? now : null;
        if (lastEnd.HasValue && released) session.Progress.Confirm(Repeat, Mark.Ready);
    }

    internal void OnDownAttack(Tick now, bool active, bool pending) {
        lastDownAttack = now;
        if (active) DownAttack(current, now);
        if (pending) DownAttack(checking, now);
    }

    private void DownAttack(Slash slash, Tick now) {
        slash.PogoStart ??= now;
        session.Progress.Confirm(Pogo, Mark.DownAttack);
    }

    internal void ObserveFacing(bool pending, bool right) {
        var slash = pending ? checking : current;
        if (slash.Turned || slash.FacingRight == right) return;
        slash.Turned = true;
        if (slash.Swung) session.Progress.Confirm(Turn, Mark.Turn);
    }

    internal void OnSwing(bool pending) {
        var slash = pending ? checking : current;
        slash.Swung = true;
        if (slash.Turned) session.Progress.Confirm(Turn, Mark.Turn);
    }

    internal void Damage(bool pending, int target, Strike strike, int damage) {
        var slash = pending ? checking : current;
        if (strike != Strike.Pogo || slash.PogoStart.HasValue)
            slash.Hits.Record(target, strike, damage);
    }

    private void Complete(Slash slash) {
        var hits = slash.Hits;
        bool pogo = slash.PogoStart.HasValue;
        bool paired = pogo && hits.SameTarget(Strike.Circlet | Strike.Pogo);
        bool turned = slash.Turned && hits.CircletDamage > 0;
        bool repeated = slash.Reopen.HasValue;
        var support = session.Capabilities.CircletTurnaround;
        bool fullTurn = turned && support == Support.Supported && hits.SameTarget(Strike.Left | Strike.Right | Strike.Needle);

        // A pinned variation can show a hit without changing the recorded result.
        Finish(slash.Trigger, hits.CircletDamage > 0);
        Finish(Pogo, paired);
        Finish(Turn, fullTurn);
        if (repeated) Finish(Repeat, hits.CircletDamage > 0);

        var move = pogo && session.Options.Tracks(Pogo) ? Pogo
            : slash.Turned && session.Options.Tracks(Turn) ? Turn
            : repeated && session.Options.Tracks(Repeat) ? Repeat : slash.Trigger;
        if (!session.Options.Tracks(move)) return;

        var data = new Measurements(new Measure(Metric.Damage, hits.CircletDamage),
            Measure.Time(move == Repeat ? Metric.Gap : Metric.Duration, move == Repeat ? slash.Reopen : slash.PogoStart - slash.Start));
        if (move == Pogo && (hits.CircletDamage > 0 || hits.PogoDamage)) {
            session.Report(Pogo, paired ? Verdict.Good : Verdict.Almost, paired ? "Circlet and pogo hit the same target"
                : !hits.PogoDamage ? "Bring the down attack into range."
                : hits.CircletDamage == 0 ? "Open the cloak closer to the target." : "Aim both hits at the same target.", data);
        }
        else if (move == Turn && support != Support.Supported) {
            session.Report(Turn, Verdict.Observed, support == Support.Unsupported
                ? "Extra turnaround hit patched on this version"
                : "Turnaround hit unverified on this version", data);
        }
        else if (hits.CircletDamage == 0) {
            session.Report(move, hits.Blocked ? Verdict.Observed : Verdict.Missed, hits.Blocked
                ? "Target took no damage" : "Open the cloak closer to the target.", data);
        }
        else if (move == Turn) {
            session.Report(Turn, fullTurn ? Verdict.Good : Verdict.Almost, fullTurn ? "Both sides and needle connected"
                : hits.SameTarget(Strike.Left | Strike.Right) ? "Add the needle follow-up."
                : "Turn while the slash is active.", data);
        }
        else session.Report(move, Verdict.Good, repeated && move == Repeat ? "Retrigger connected" : "Circlet connected", data);
    }

    private void Finish(Technique move, bool successful) {
        if (successful) session.Progress.Confirm(move, Mark.Finish);
        else session.Progress.Cancel(move);
    }

    internal void Reset() {
        OnLanding();
        session.Progress.Cancel(Float);
        lastDownAttack = blockedAt = null;
        current.Hits.Clear();
        checking.Hits.Clear();
    }
}
