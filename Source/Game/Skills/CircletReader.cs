using System;
using HutongGames.PlayMaker;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using UnityEngine;

namespace SpeedrunGym.Game;

internal sealed class CircletReader {
    internal const string Cooldown = "brolly_spike_cooldown_check";

    // The cooldown check may reject a new slash after its hitbox already dealt damage.
    private sealed class Effect {
        internal GameObject? Source;
        internal readonly CircletWindow Window = new();
        internal bool Assigned => !ReferenceEquals(Source, null);
        internal CircletWindow? Live => Source && Source!.activeInHierarchy ? Window : null;
    }

    private readonly Circlet circlet;
    private Effect active = new(), checking = new();
    private GameObject? blocker;

    internal CircletReader(Circlet circlet, Control jump) {
        this.circlet = circlet;
        jump.Released.Observe(now => {
            if (circlet.CloakReleased.Observed || circlet.CloakReady.Observed)
                circlet.ReleaseCloak(now, active.Live, checking.Live);
        });
    }

    internal void Reset() => active.Source = checking.Source = blocker = null;

    internal void AfterHero(HeroController hero, Tick now) {
        if (active.Assigned || checking.Assigned || !ReferenceEquals(blocker, null))
            UpdateEffects(now, hero.cState.facingRight);
    }

    internal void OnState(HeroController hero, Fsm fsm, string state, Tick now) {
        if (state is not ("Pause" or "Deactivate") || !circlet.Observed) return;
        var effect = fsm.GameObject;
        if (!effect) return;
        var name = effect.name;
        if (!name.StartsWith("Tool_brolly_spike", StringComparison.Ordinal)) return;
        if (state == "Pause") {
            bool right = hero.cState.facingRight;
            UpdateEffects(now, right);
            if (active.Source == effect) FinishEffect(now, false);
            if (checking.Assigned) circlet.RejectStrike(checking.Window, false);
            checking.Source = effect;
            circlet.BeginStrike(checking.Window, now, name.StartsWith("Tool_brolly_spike_dj", StringComparison.Ordinal), right);
        }
        else if (checking.Source == effect) {
            circlet.RejectStrike(checking.Window, true);
            checking.Source = null;
            if (!circlet.ReopenBlocked.Observed) return;
            blocker = fsm.Variables.FindFsmGameObject("Slasher")?.Value;
            if (!blocker) circlet.Unblocked(null);
        }
    }

    internal void Checked(Fsm fsm, Tick now) {
        if (!checking.Assigned || fsm.GameObject != checking.Source || fsm.ActiveStateName != "Check" || checking.Live == null)
            return;
        if (active.Assigned) FinishEffect(now, active.Live == null);
        (active, checking) = (checking, active);
    }

    private void UpdateEffects(Tick now, bool right) {
        if (active.Assigned) {
            circlet.UpdateStrike(active.Window, right);
            if (active.Live == null) FinishEffect(now, true);
        }
        if (checking.Assigned) {
            circlet.UpdateStrike(checking.Window, right);
            if (checking.Live == null) {
                circlet.RejectStrike(checking.Window, false);
                checking.Source = null;
            }
        }
        if (!ReferenceEquals(blocker, null) && (!blocker || !blocker!.activeInHierarchy)) {
            circlet.Unblocked(now);
            blocker = null;
        }
    }

    private void FinishEffect(Tick now, bool finished) {
        circlet.EndStrike(active.Window, now, finished);
        active.Source = null;
    }

    internal void Damage(HeroController hero, HealthManager target, HitInstance hit, int before) {
        if ((!active.Assigned && !checking.Assigned) || hit.Source == null || !circlet.StrikeEnded.Observed) return;
        int damage = Math.Max(0, before - target.hp);
        var source = hit.Source.transform;
        if (hit.RepresentingTool == GlobalSettings.Gameplay.BrollySpikeTool) {
            var side = Strike.Circlet;
            for (var part = source; part; part = part.parent) {
                if (part.gameObject == active.Source || part.gameObject == checking.Source) {
                    var owner = part.gameObject == active.Source ? active : checking;
                    owner.Window.Hits.Record(target.GetInstanceID(), side, damage);
                    return;
                }
                if (part.name == "Damager L") side = Strike.Left;
                else if (part.name == "Damager R") side = Strike.Right;
            }
            return;
        }

        if (!circlet.StrikePogo.Observed && !circlet.StrikeTurn.Observed) return;
        if (!hit.IsNailDamage || !source.IsChildOf(hero.transform)) return;
        bool pogo = hero.downSlashDamager && hero.downSlashDamager.transform == source
            || hero.altDownSlashDamager && hero.altDownSlashDamager.transform == source
            || hero.currentDownspike && source.IsChildOf(hero.currentDownspike.transform);
        if (pogo ? !circlet.StrikePogo.Observed : !circlet.StrikeTurn.Observed) return;
        int id = target.GetInstanceID();
        Record(active.Live);
        Record(checking.Live);

        void Record(CircletWindow? window) {
            if (window == null) return;
            circlet.UpdateStrike(window, hero.cState.facingRight);
            if (pogo && !window.PogoDelay.HasValue) return;
            window.Hits.Record(id, pogo ? Strike.Pogo : Strike.Needle, damage);
        }
    }
}
