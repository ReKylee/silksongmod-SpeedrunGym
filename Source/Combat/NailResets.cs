using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Combat;

// The cooldown callback and the dash callback can describe the same air dash.
internal sealed class NailResets {
    private Pending<bool> opening, request;
    private ActionWindow followUp;
    private NailRecovery recovery;
    private const int RecoveryTimeoutMs = 1500;
    private readonly List<TechniqueState> listeners = [];

    internal bool Enabled => listeners.Exists(static move => move.Active);
    internal Watch Waiting => followUp.Waiting;
    internal bool WaitingForDash => opening.Active && !followUp.Active && !request.Active;
    internal event Action<bool>? Jumped;
    private event Action<bool>? Swung;
    internal event Action<bool>? Dashed;
    internal event Action<NailRecovery, Tick, Tick, Interval?>? Followed;
    internal event Action<bool>? DashMissed;
    internal event Action<bool>? SwingMissed;
    internal event Action? Cleared;

    internal void AfterSwing(TechniqueState move, Action<bool> start) {
        listeners.Add(move);
        Swung += start;
    }

    internal void Observe(in ActionObservation observation) => followUp.Observe(observation);

    internal void BeforeHero(Tick now, float cooldown, bool requested, bool spent) {
        if (followUp.Active || !opening.Active) return;
        recovery.Sample(now, cooldown);
        if (requested) request.Set(now, spent);
    }

    internal void OnJump() {
        if (!followUp.Active) Jumped?.Invoke(opening.Active && !opening.Value);
    }

    internal void OnLanding() {
        if (!opening.Active) Cleared?.Invoke();
    }

    internal void OnDash(in DashObservation dash) {
        if (!dash.Airborne) Reset();
        else BeginFollowUp(dash.Time, dash.Cooldown, dash.AttackQueued);
    }

    internal void OnCooldownReset(Tick now, float before) {
        BeginFollowUp(now, before, false);
        if (followUp.Active) recovery.ConfirmReset();
    }

    private void BeginFollowUp(Tick now, float before, bool queued) {
        if (followUp.Active) {
            if (queued) followUp.ObserveQueue(now, true);
            return;
        }
        if (!opening.Recent(now, RecoveryTimeoutMs)) return;
        recovery.Sample(now, before);
        followUp.Begin(QueuedAction.Attack, now, new(false, queued), RecoveryTimeoutMs);
        request.Clear();
        Dashed?.Invoke(opening.Value);
    }

    internal void OnSwing(in AttackObservation attack) {
        Expire(attack.Time);
        if (followUp.Start is { } dash)
            Followed?.Invoke(recovery, dash, attack.Time, followUp.Delay(attack.Time));
        else if (request.Active) DashMissed?.Invoke(request.Value);

        // A finishing swing can also open the next attempt.
        request.Clear();
        followUp = default;
        recovery = default;
        opening.Set(attack.Time, attack.Airborne);
        recovery.Sample(attack.Time, attack.Cooldown);
        Swung?.Invoke(attack.Airborne);
    }

    internal void Expire(Tick now) {
        if (!opening.Active) return;
        if (request.Active) {
            if (request.Recent(now, RecoveryTimeoutMs)) return;
            DashMissed?.Invoke(request.Value);
        }
        else if (followUp.Active) {
            if (!followUp.Expired(now)) return;
            SwingMissed?.Invoke(followUp.Requested);
        }
        else if (opening.Recent(now, RecoveryTimeoutMs)) return;
        Reset();
    }

    internal void Reset() {
        request.Clear();
        opening.Clear();
        followUp = default;
        recovery = default;
        Cleared?.Invoke();
    }
}
