using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class Circlet(PracticeSession session) {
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
    internal bool Airborne { get; set; }

    internal void OnJump() {
        Airborne = true;
        session.Confirm(DoubleJump, Mark.Jump);
        session.Confirm(Pogo, Mark.Jump);
        session.Confirm(Turn, Mark.Jump);
    }

    internal void JumpReleased(Tick now, bool duringStrike) {
        if (Airborne) session.Confirm(DoubleJump, Mark.ReleaseJump);
        if (!duringStrike && !now.Within(lastEnd, 1200)) return;
        released = true;
        session.Confirm(Repeat, Mark.ReleaseJump);
    }

    internal void Begin(Tick now, bool doubleJump, bool facingRight) {
        checking.Hits.Clear();
        checking.Start = now;
        checking.Trigger = doubleJump ? DoubleJump : Float;
        checking.FacingRight = facingRight;
        checking.Turned = checking.Swung = false;
        checking.PogoStart = null;
        checking.Reopen = now.Within(lastEnd, 1200) ? now - lastEnd : null;

        session.Confirm(checking.Trigger, doubleJump ? Mark.DoubleJump : Mark.Effect);
        if (!doubleJump) {
            session.Confirm(Turn, Mark.Effect);
            session.Confirm(Pogo, Mark.Effect);
        }
        if (!checking.Reopen.HasValue) {
            released = false;
            session.Confirm(Repeat, Mark.Effect);
        }
        if (lastDownAttack?.Frame == now.Frame) DownAttack(checking, now);
    }

    internal void Activate() => (current, checking) = (checking, current);

    internal void Rejected(bool blocked) {
        if (blocked) blockedAt = checking.Start;
        // The cooldown check happens after the first possible damage callback.
        if (checking.Hits.CircletDamage > 0 || checking.Hits.PogoDamage) Complete(checking);
    }

    internal void BlockerEnded(Tick now, bool measured) {
        if (blockedAt is not { } attempted) return;
        session.Cancel(Repeat);
        session.Report(Repeat, Verdict.Almost, "Wait for the previous slash to end.",
            new(Measure.Time(Metric.Gap, measured ? attempted - now : null)));
        blockedAt = null;
    }

    internal void End(Tick now, bool ended) {
        Complete(current);
        lastEnd = ended ? now : null;
        if (ended && released) session.Confirm(Repeat, Mark.Ready);
    }

    internal void OnDownAttack(Tick now, bool active, bool pending) {
        lastDownAttack = now;
        if (active) DownAttack(current, now);
        if (pending) DownAttack(checking, now);
    }

    private void DownAttack(Slash slash, Tick now) {
        slash.PogoStart ??= now;
        session.Confirm(Pogo, Mark.DownAttack);
    }

    internal void ObserveFacing(bool pending, bool right) {
        var slash = pending ? checking : current;
        if (slash.Turned || slash.FacingRight == right) return;
        slash.Turned = true;
        if (slash.Swung) session.Confirm(Turn, Mark.Turn);
    }

    internal void OnSwing(bool pending) {
        var slash = pending ? checking : current;
        slash.Swung = true;
        if (slash.Turned) session.Confirm(Turn, Mark.Turn);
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
        if (pogo) Finish(Pogo, paired);
        if (slash.Turned) Finish(Turn, fullTurn);
        if (repeated) Finish(Repeat, hits.CircletDamage > 0 && slash.Trigger == Float);

        var move = pogo && session.Tracks(Pogo) ? Pogo
            : slash.Turned && session.Tracks(Turn) ? Turn
            : repeated && session.Tracks(Repeat) ? Repeat : slash.Trigger;
        if (!session.Tracks(move)) return;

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
        if (successful) session.Confirm(move, Mark.Finish);
        else session.Cancel(move);
    }

    internal void Reset() {
        lastDownAttack = lastEnd = blockedAt = null;
        released = Airborne = false;
        current.Hits.Clear();
        checking.Hits.Clear();
    }
}
