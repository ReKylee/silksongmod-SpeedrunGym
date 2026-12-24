using System;
using HutongGames.PlayMaker;
using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Combat;

namespace SpeedrunGym.Game;

internal sealed class CircletEffects(Circlet strikes) {
    private GameObject? active, pending, blocker;

    internal void Configure() => strikes.Configure();
    internal bool Enabled => strikes.Enabled;
    internal bool Watching => !ReferenceEquals(active, null) || !ReferenceEquals(pending, null) || !ReferenceEquals(blocker, null);

    private static bool IsStrike(Fsm fsm) =>
        fsm.Name == "brolly_spike_cooldown_check" && fsm.GameObject != null
        && fsm.GameObject.name.StartsWith("Tool_brolly_spike", StringComparison.Ordinal);

    internal static bool NeedsState(Fsm fsm, string state) =>
        state is "Pause" or "Deactivate" && IsStrike(fsm);

    internal void Enter(HeroController hero, Fsm fsm, string state, Tick now) {
        var effect = fsm.GameObject;
        if (state == "Pause") {
            Observe(now, hero.cState.facingRight);
            if (active == effect) End(now);
            if (pending != null) strikes.Rejected(false);
            pending = effect;
            bool doubleJump = effect.name.StartsWith("Tool_brolly_spike_dj", StringComparison.Ordinal);
            strikes.Begin(now, doubleJump, hero.cState.facingRight);
        }
        else if (pending == effect) {
            blocker = fsm.Variables.FindFsmGameObject("Slasher")?.Value;
            strikes.Rejected(true);
            if (blocker == null) strikes.BlockerEnded(now, false);
            pending = null;
        }
    }

    internal bool Checking(Fsm fsm) => pending != null && pending == fsm.GameObject && IsStrike(fsm);

    internal void Checked(Fsm fsm, Tick now) {
        if (fsm.ActiveStateName != "Check" || !Alive(pending)) return;
        if (!ReferenceEquals(active, null)) End(now);
        active = pending;
        pending = null;
        strikes.Activate();
    }

    internal void Observe(Tick now, bool right) {
        // A destroyed Unity object still has an open attempt until this observation.
        if (!ReferenceEquals(active, null)) {
            if (strikes.WatchesTurns) strikes.ObserveFacing(false, right);
            if (!Alive(active)) End(now);
        }
        if (!ReferenceEquals(pending, null)) {
            if (strikes.WatchesTurns) strikes.ObserveFacing(true, right);
            if (!Alive(pending)) {
                strikes.Rejected(false);
                pending = null;
            }
        }
        if (!ReferenceEquals(blocker, null) && !Alive(blocker)) {
            strikes.BlockerEnded(now, true);
            blocker = null;
        }
    }

    private static bool Alive(GameObject? obj) => obj != null && obj.activeInHierarchy;

    private void End(Tick now) {
        strikes.End(now, !Alive(active));
        active = null;
    }

    internal void OnJump() => strikes.OnJump();
    internal void OnLanding() => strikes.OnLanding();
    internal void Expire(Tick now) => strikes.Expire(now);
    internal void JumpReleased(Tick now) {
        if (strikes.WatchesRelease) strikes.JumpReleased(now, Alive(active), Alive(pending));
    }

    internal void OnSwing() {
        if (!strikes.WatchesTurns) return;
        if (Alive(active)) strikes.OnSwing(false);
        if (Alive(pending)) strikes.OnSwing(true);
    }

    internal void DownAttack(Tick now) {
        if (strikes.WatchesPogo) strikes.OnDownAttack(now, Alive(active), Alive(pending));
    }

    internal void Damage(HeroController hero, HealthManager target, HitInstance hit, int before) {
        if (active == null && pending == null || hit.Source == null) return;
        var source = hit.Source.transform;
        int id = target.GetInstanceID();
        int damage = Math.Max(0, before - target.hp);
        if (hit.RepresentingTool == GlobalSettings.Gameplay.BrollySpikeTool) {
            var side = Strike.Circlet;
            for (var parent = source; parent != null; parent = parent.parent) {
                if (parent.gameObject == active || parent.gameObject == pending) {
                    strikes.Damage(parent.gameObject == pending, id, side, damage);
                    return;
                }
                if (parent.name == "Damager L") side = Strike.Left;
                else if (parent.name == "Damager R") side = Strike.Right;
            }
            return;
        }

        if (!strikes.WatchesTurns && !strikes.WatchesPogo || !hit.IsNailDamage || !source.IsChildOf(hero.transform)) return;
        var kind = hero.downSlashDamager != null && source == hero.downSlashDamager.transform
            || hero.altDownSlashDamager != null && source == hero.altDownSlashDamager.transform
            || hero.currentDownspike != null && source.IsChildOf(hero.currentDownspike.transform)
            ? Strike.Pogo : Strike.Needle;
        if (active != null) strikes.Damage(false, id, kind, damage);
        if (pending != null) strikes.Damage(true, id, kind, damage);
    }

    internal void Reset() {
        active = pending = blocker = null;
        strikes.Reset();
    }
}
