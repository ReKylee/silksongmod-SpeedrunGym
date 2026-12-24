using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal readonly struct ContactDash(DashObservation dash, bool connected, bool protectedAtHit, bool protectedAtDash,
    bool canAttack, Interval? elapsed = null, Interval? delay = null) {
    internal DashObservation Dash { get; } = dash;
    internal bool Connected { get; } = connected;
    internal bool ProtectedAtHit { get; } = protectedAtHit;
    internal bool ProtectedAtDash { get; } = protectedAtDash;
    internal bool CanAttack { get; } = canAttack;
    internal Interval? Elapsed { get; } = elapsed;
    internal Interval? Delay { get; } = delay;
}

internal sealed class ContactRoute {
    private readonly List<(TechniqueState Move, int Variant, Action<ContactDash> Follow)> moves = [];

    internal void AfterDash(TechniqueState move, Action<ContactDash> follow, int variant = -1) =>
        moves.Add((move, variant, follow));

    internal bool Watches(Watch inputs = Watch.None) {
        foreach (var (move, _, _) in moves)
            if (move.Active && (move.Watch & inputs) == inputs) return true;
        return false;
    }

    internal void Confirm(Mark mark) {
        foreach (var (move, variant, _) in moves) move.Confirm(mark, variant);
    }

    internal void Dash(in ContactDash dash) {
        foreach (var (move, _, follow) in moves)
            if (move.Active) follow(dash);
    }

    internal void End(ICollection<TechniqueState> continuing) {
        foreach (var (move, _, _) in moves)
            if (!continuing.Contains(move)) move.Cancel();
    }
}

internal sealed class ContactDashes {
    private enum Target { Unknown, Enemy, Obstacle }
    private Target target;
    private bool hitEnemy, protectedAtHit;
    private Tick? downAttack, contact;
    private ActionWindow travel;
    private DashSlash slash;
    private readonly Dictionary<TechniqueState, Action<TechniqueState, Interval?, bool>> followUps = new();

    internal ContactRoute Pogo { get; } = new();
    internal ContactRoute Clawline { get; } = new();
    internal bool WatchesPogo => Pogo.Watches();
    internal bool WatchesClawline => Clawline.Watches();
    internal bool Active => travel.Active || contact.HasValue;
    internal bool CanStartCombo => travel.Active && Clawline.Watches(Watch.Attack);
    internal Watch Waiting => travel.Active && !hitEnemy && Clawline.Watches(Watch.Dash) ? travel.Waiting : slash.Waiting;

    internal void Observe(in ActionObservation observation) {
        if (observation.Action == QueuedAction.Dash) travel.Observe(observation);
        else if (slash.Active) slash.Observe(observation);
    }

    internal void OnJump() => Pogo.Confirm(Mark.Jump);

    internal void OnDownAttack(Tick now) {
        if (slash.Active) WrongDirection();
        EndClawline();
        if (contact.HasValue && contact.Value.Frame != now.Frame) EndPogo();
        downAttack = now;
        Pogo.Confirm(Mark.DownAttack);
    }

    internal void OnPogo(Tick now, bool protection) {
        if (contact?.Frame == now.Frame) return;
        CancelSlash();
        EndClawline();
        contact = now;
        downAttack = null;
        protectedAtHit = protection;
        Pogo.Confirm(Mark.Contact);
    }

    internal void OnClawline(Tick now, bool direct) {
        CancelSlash();
        EndPogo();
        target = direct ? Target.Enemy : Target.Unknown;
        hitEnemy = protectedAtHit = false;
        if (!WatchesClawline) return;
        travel.Begin(QueuedAction.Dash, now);
        Clawline.Confirm(Mark.Clawline);
    }

    internal void OnObstacle() {
        target = Target.Obstacle;
        hitEnemy = false;
    }

    internal void OnIdle() => target = Target.Unknown;

    internal void OnEnemyBounce(bool protection) {
        if (!travel.Active || target == Target.Obstacle) return;
        hitEnemy = true;
        protectedAtHit |= protection;
        Clawline.Confirm(Mark.Contact);
    }

    // Hook recoil can share a bounce callback with pogo and reopens the dash window.
    internal bool IsClawlineRecoil(bool harpoon) => harpoon || target != Target.Unknown;

    internal void OnRecoil(Tick now, bool protection) {
        if (!travel.Active) OnClawline(now, target == Target.Enemy);
        else travel.Begin(QueuedAction.Dash, now);
        OnEnemyBounce(protection);
    }

    internal bool OnDash(in DashObservation dash, bool protection, bool canAttack) {
        if (travel.Active) {
            if (!travel.Expired(dash.Time))
                Clawline.Dash(new(dash, hitEnemy, protectedAtHit, protection, canAttack, delay: travel.Delay(dash.Time)));
            EndClawline();
        }
        else if (contact is { } at) {
            if (dash.Time.Within(at, 1200))
                Pogo.Dash(new(dash, true, protectedAtHit, protection, false, elapsed: dash.Time - at));
            EndPogo();
        }
        foreach (var move in followUps.Keys)
            if (move.Tracked) return true;
        return false;
    }

    internal void FollowSlash(TechniqueState move, in ContactDash hit, Action<TechniqueState, Interval?, bool> finish) {
        if (followUps.Count == 0) slash.Begin(hit.Dash, hit.CanAttack);
        followUps.Add(move, finish);
    }

    internal void OnSwing(in AttackObservation swing) {
        if (!slash.Active) return;
        if (!slash.TryFinish(swing, out var delay, out bool turned)) {
            WrongDirection();
            return;
        }
        foreach (var (move, finish) in followUps) finish(move, delay, turned);
        followUps.Clear();
    }

    private void WrongDirection() {
        foreach (var move in followUps.Keys)
            move.Report(Verdict.Almost, "Slash horizontally after the dash.", compact: "Slash sideways");
        CancelSlash();
    }

    internal void Expire(Tick now) {
        if ((contact ?? downAttack) is { } start && !now.Within(start, 1200)) EndPogo();
        if (travel.Expired(now)) EndClawline();
        if (slash.Expired(now)) CancelSlash();
    }

    internal void EndPogo() {
        downAttack = contact = null;
        if (!travel.Active) Pogo.End(followUps.Keys);
    }

    internal void EndClawline() {
        target = Target.Unknown;
        hitEnemy = false;
        if (!travel.Active) return;
        travel = default;
        Clawline.End(followUps.Keys);
    }

    internal void CancelSlash() {
        foreach (var move in followUps.Keys) move.Cancel();
        followUps.Clear();
        slash = default;
    }

    internal void Reset() {
        EndClawline();
        EndPogo();
        CancelSlash();
    }
}
