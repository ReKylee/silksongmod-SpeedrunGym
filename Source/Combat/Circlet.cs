using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal sealed class CircletSlash {
    private SkillMatch result;
    internal readonly TargetHits Hits = new();
    internal Tick Start;
    internal Tick? PogoStart;
    internal Interval? Reopen;
    internal bool DoubleJump, CanRearm, FacingRight, Turned, Swung;

    internal void Begin(Tick now, bool doubleJump, bool facingRight, Interval? reopen) {
        Hits.Clear();
        Start = now;
        DoubleJump = doubleJump;
        CanRearm = !doubleJump;
        FacingRight = facingRight;
        Turned = Swung = false;
        PogoStart = null;
        Reopen = reopen;
        result = default;
    }

    internal void Match(TechniqueState move, MatchKind kind, Verdict outcome, string text) {
        var data = new Measurements(new Measure(Metric.Damage, Hits.CircletDamage),
            kind == MatchKind.Timing ? Measure.Time(Metric.Gap, Reopen) : Measure.Time(Metric.Duration, PogoStart - Start));
        if (outcome == Verdict.Good) move.Confirm(Mark.Finish);
        else move.Cancel();
        result.Offer(move, kind, outcome, text, data);
    }

    internal void Damage(TechniqueState move, MatchKind kind, string success) {
        if (Hits.CircletDamage > 0) Match(move, kind, Verdict.Good, success);
        else Miss(move, kind);
    }

    internal void Miss(TechniqueState move, MatchKind kind) =>
        Match(move, kind, Hits.Blocked ? Verdict.Observed : Verdict.Missed,
            Hits.Blocked ? "Target took no damage" : "Open the cloak closer to the target.");

    internal void Publish() => result.Publish();
}

internal enum CircletWatch { Strike, Pogo, Turn, Reopen }

internal sealed class Circlet {
    // Damage can arrive while the game is still checking the new effect's cooldown.
    private CircletSlash current = new(), checking = new();
    private readonly List<(TechniqueState Move, CircletWatch Watch, double Window)> observers = [];
    private Tick? lastDownAttack, lastEnd, blockedAt;
    private bool released, airborne, watchReopen;
    private double reopenMs;

    internal bool Enabled { get; private set; }
    internal bool WatchesTurns { get; private set; }
    internal bool WatchesPogo { get; private set; }
    internal bool WatchesRelease { get; private set; }
    internal event Action? Jumped, Landed, JumpReleasedInAir, FloatReleased, Reopened, ReopenCancelled;
    internal event Action<Interval?>? Blocked;
    internal event Action<CircletSlash>? Began, Finished, RejectedStrike;
    internal event Action? DownAttack, TurnWithSwing;

    internal void WatchStrike(TechniqueState move, CircletWatch watch = CircletWatch.Strike, double windowMs = 0) {
        observers.Add((move, watch, windowMs));
    }

    internal void WatchJump(TechniqueState move) {
        Jumped += () => move.Confirm(Mark.Jump);
        Landed += move.Cancel;
    }

    internal void WatchCloak(TechniqueState move, CircletWatch watch) {
        WatchStrike(move, watch);
        WatchJump(move);
        Began += slash => {
            if (!slash.DoubleJump) move.Confirm(Mark.Effect);
        };
        RejectedStrike += _ => move.Cancel();
    }

    internal void WatchHit(TechniqueState move, Mark trigger, Predicate<CircletSlash> accepts) {
        WatchStrike(move);
        Began += slash => {
            if (accepts(slash)) move.Confirm(trigger);
        };
        RejectedStrike += slash => {
            if (accepts(slash)) move.Cancel();
        };
        Finished += slash => {
            if (move.Active && accepts(slash)) slash.Damage(move, MatchKind.Basic, "Circlet connected");
        };
    }

    internal void Configure() {
        Enabled = WatchesTurns = WatchesPogo = WatchesRelease = watchReopen = false;
        reopenMs = 0;
        foreach (var (move, watch, window) in observers) {
            if (!move.Active) continue;
            Enabled = true;
            WatchesTurns |= watch == CircletWatch.Turn;
            WatchesPogo |= watch == CircletWatch.Pogo;
            if (watch == CircletWatch.Reopen) {
                watchReopen = true;
                reopenMs = Math.Max(reopenMs, window);
            }
            WatchesRelease |= (move.Watch & Watch.Jump) != 0;
        }
        if (!watchReopen) CancelRepeat();
    }

    internal void OnJump() {
        airborne = true;
        Jumped?.Invoke();
    }

    internal void OnLanding() {
        airborne = false;
        lastDownAttack = null;
        // Both effects can outlive the landing, even into the next jump.
        current.CanRearm = checking.CanRearm = false;
        Landed?.Invoke();
        CancelRepeat();
    }

    internal void Expire(Tick now) {
        if (lastEnd.HasValue && !now.Within(lastEnd, reopenMs)) CancelRepeat();
    }

    private void CancelRepeat() {
        released = false;
        lastEnd = blockedAt = null;
        ReopenCancelled?.Invoke();
    }

    internal void JumpReleased(Tick now, bool active, bool pending) {
        if (airborne) JumpReleasedInAir?.Invoke();
        if (!watchReopen || !(active && current.CanRearm || pending && checking.CanRearm || now.Within(lastEnd, reopenMs))) return;
        released = true;
        FloatReleased?.Invoke();
        if (lastEnd.HasValue) Reopened?.Invoke();
    }

    internal void Begin(Tick now, bool doubleJump, bool facingRight) {
        var gap = !doubleJump && now.Within(lastEnd, reopenMs) ? now - lastEnd : null;
        checking.Begin(now, doubleJump, facingRight, gap);
        lastEnd = null;
        released = false;
        Began?.Invoke(checking);
        if (lastDownAttack?.Frame == now.Frame) Pogo(checking, now);
    }

    internal void Activate() => (current, checking) = (checking, current);

    internal void Rejected(bool blocked) {
        if (watchReopen && blocked && checking.CanRearm) blockedAt = checking.Start;
        if (checking.Hits.CircletDamage > 0 || checking.Hits.PogoDamage) Complete(checking);
        else RejectedStrike?.Invoke(checking);
    }

    internal void BlockerEnded(Tick now, bool measured) {
        if (blockedAt is not { } attempted) return;
        blockedAt = null;
        Blocked?.Invoke(measured ? attempted - now : null);
    }

    internal void End(Tick now, bool ended) {
        lastEnd = watchReopen && ended && current.CanRearm ? now : null;
        Complete(current);
        if (lastEnd.HasValue && released) Reopened?.Invoke();
    }

    internal void OnDownAttack(Tick now, bool active, bool pending) {
        lastDownAttack = now;
        if (active) Pogo(current, now);
        if (pending) Pogo(checking, now);
    }

    private void Pogo(CircletSlash slash, Tick now) {
        slash.PogoStart ??= now;
        DownAttack?.Invoke();
    }

    internal void ObserveFacing(bool pending, bool right) {
        var slash = pending ? checking : current;
        if (slash.Turned || slash.FacingRight == right) return;
        slash.Turned = true;
        if (slash.Swung) TurnWithSwing?.Invoke();
    }

    internal void OnSwing(bool pending) {
        var slash = pending ? checking : current;
        slash.Swung = true;
        if (slash.Turned) TurnWithSwing?.Invoke();
    }

    internal void Damage(bool pending, int target, Strike strike, int damage) {
        var slash = pending ? checking : current;
        if (strike != Strike.Pogo || slash.PogoStart.HasValue) slash.Hits.Record(target, strike, damage);
    }

    private void Complete(CircletSlash slash) {
        Finished?.Invoke(slash);
        slash.Publish();
    }

    internal void Reset() {
        OnLanding();
        foreach (var (move, _, _) in observers) move.Cancel();
        current.Hits.Clear();
        checking.Hits.Clear();
    }
}
