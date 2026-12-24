using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

// All routes see the same sprint attack and the same first opportunity after a dash.
internal sealed class DashCancels {
    private readonly List<TechniqueState> starters = [];
    private readonly List<Route> routes = [];
    private ActionWindow dash;
    private DashSlash slash;
    private bool jumping;
    private bool Active => dash.Active || slash.Active || routes.Exists(static r => r.Chain.Active);
    internal bool Enabled => starters.Exists(static move => move.Active);
    internal Watch Waiting => dash.Waiting | slash.Waiting;

    private sealed class Route(ActionChain chain, Action<Measurements> finish, Action<Mark>? missed) {
        internal ActionChain Chain => chain;
        internal void Finish() {
            finish(chain.Times);
            chain.Reset();
        }
        internal void Miss() => missed?.Invoke(chain.Remaining);
    }

    internal event Action<Interval?>? GroundDash;

    internal void AfterSprint(TechniqueState move) => starters.Add(move);

    internal void AfterCancel(ActionChain chain, Action<Measurements> finish, Action<Mark>? missed = null) {
        AfterSprint(chain.Move);
        routes.Add(new Route(chain, finish, missed));
    }

    internal void Observe(in ActionObservation observation) {
        dash.Observe(observation);
        slash.Observe(observation);
    }

    internal void OnSprint(bool sprinting) {
        if (Active) return;
        if (sprinting) ConfirmOpening(Mark.Sprint);
        else Reset();
    }

    internal void OnSprintAttack(Tick now) {
        Interrupt();
        dash.Begin(QueuedAction.Dash, now);
        ConfirmOpening(Mark.Sprint);
        ConfirmOpening(Mark.SprintAttack);
    }

    internal void OnRelease() {
        if (dash.Active) ConfirmOpening(Mark.ReleaseDash);
    }

    private void ConfirmOpening(Mark mark) {
        foreach (var move in starters) move.Confirm(mark);
    }

    internal bool OnDash(in DashObservation action) {
        if (!Active) return false;
        if (action.Downward) {
            Interrupt();
            return false;
        }
        if (action.AirDash && !dash.Active) {
            jumping = false;
            Advance(Mark.AirDash, action.Time);
            return BeginSlash(action);
        }
        if (!dash.Active || dash.Expired(action.Time) || action.Airborne || action.AirDash || !action.Grounded) {
            Interrupt();
            return false;
        }
        var delay = dash.Delay(action.Time);
        var elapsed = delay ?? (action.Time - dash.Start!.Value);
        dash = default;
        GroundDash?.Invoke(delay);
        foreach (var route in routes) {
            var chain = route.Chain;
            if (!chain.Move.Active) continue;
            chain.Begin(action.Time);
            if (!chain.InWindow(elapsed)) chain.Reset();
            else chain.Move.Confirm(Mark.CancelDash);
        }
        return BeginSlash(action);
    }

    private bool BeginSlash(in DashObservation action) {
        if (!routes.Exists(static r => r.Chain.Active && (r.Chain.Remaining & Mark.Attack) != 0)) return false;
        slash.Begin(action);
        return routes.Exists(static r => r.Chain.Active && r.Chain.Move.Tracked);
    }

    internal void OnJump(Tick now) {
        if (!Active) return;
        if (dash.Active) {
            Reset();
            return;
        }
        Advance(Mark.Jump, now);
        jumping = Active;
    }

    internal void OnSwing(in AttackObservation attack) {
        if (!Active || dash.Start?.Frame == attack.Time.Frame) return;
        if (!slash.Active) {
            Interrupt();
            return;
        }
        if (slash.TryFinish(attack, out var delay, out _)) {
            Advance(Mark.Attack, attack.Time, delay);
            return;
        }

        if (jumping) Interrupt();
        else {
            var route = routes.Find(static r => r.Chain.Active && r.Chain.Move.Tracked);
            route?.Chain.Move.Report(Verdict.Almost, "Slash sideways after the dash.", compact: "Slash sideways");
            Reset();
        }
    }

    // A slash can finish one route while a longer one still needs Jump.
    // Keep the shorter result until the pair succeeds or its window closes.
    private void Advance(Mark action, Tick now, Interval? delay = null) {
        bool pending = routes.Exists(static route => route.Chain.Complete);
        bool advanced = false, partial = false;
        foreach (var route in routes) {
            var chain = route.Chain;
            if (!chain.Active || chain.Complete) continue;
            if (!chain.Accept(action, now, delay)) {
                if (!pending) route.Miss();
                chain.Reset();
                continue;
            }
            advanced |= chain.Move.Tracked;
            partial |= chain.Partial && chain.Move.Tracked;
        }
        foreach (var route in routes) {
            if (!route.Chain.Complete) continue;
            if (pending && advanced) route.Chain.Reset();
            else if (!partial || !route.Chain.Move.Tracked) route.Finish();
        }
        if (!routes.Exists(static r => r.Chain.Active)) Reset();
    }

    internal void OnLanding() {
        if (jumping) Interrupt();
    }

    internal void Expire(Tick now) {
        if (!Active) return;
        if (dash.Active) {
            if (dash.Expired(now)) Reset();
            return;
        }
        bool pending = routes.Exists(static r => r.Chain.Complete);
        bool waiting = false;
        foreach (var route in routes) {
            var chain = route.Chain;
            if (!chain.Active || chain.Complete) continue;
            if (chain.Expired(now)) {
                if (!pending) route.Miss();
                chain.Reset();
            }
            else waiting = true;
        }
        if (!waiting && (pending || slash.Active || jumping)) Interrupt();
    }

    internal void Interrupt() {
        bool pending = routes.Exists(static route => route.Chain.Complete);
        foreach (var route in routes) {
            if (route.Chain.Complete) route.Finish();
            else if (route.Chain.Active && !pending) route.Miss();
        }
        Reset();
    }

    internal void Reset() {
        dash = default;
        slash = default;
        jumping = false;
        foreach (var route in routes) route.Chain.Reset();
        foreach (var move in starters) move.Cancel();
    }
}
