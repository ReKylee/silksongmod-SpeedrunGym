using System;
using BepInEx.Configuration;
using HarmonyLib;
using HutongGames.PlayMaker;
using SpeedrunGym.Source;
using UnityEngine;

namespace SpeedrunGym.Coaching;

internal static class SawtoothDetector {
    internal static ConfigEntry<bool> Enabled = null!;

    // A new effect can overlap the previous effect for one update before the
    // native cooldown check rejects it. Keep their evidence separate.
    private static readonly Attempt first = new();
    private static readonly Attempt second = new();
    private static Attempt? active;
    private static Attempt? pending;
    private static CoachTime? lastDownAttack;
    private static CoachTime? lastEffectEnded;
    private static CoachTime? blockedRetrigger;
    private static GameObject? blockingEffect;
    private static bool? legacyTurnaroundAvailable;

    private sealed class Attempt {
        internal GameObject? Effect;
        internal CoachTime Started;
        internal CoachTime? PogoStarted;
        internal CircletTrigger Trigger;
        internal bool FacingRight;
        internal bool Turned;
        internal bool Retriggered;
        internal CoachTime? PreviousEffectEnded;
        internal readonly SawtoothHits Hits = new();

        internal void Clear() {
            Effect = null;
            PogoStarted = null;
            PreviousEffectEnded = null;
            Turned = Retriggered = false;
            Hits.Clear();
        }

        internal bool Owns(GameObject source) => Effect != null && source.transform.IsChildOf(Effect.transform);

        internal SawtoothEvidence Evidence => new(Trigger, PogoStarted.HasValue,
            Hits.CircletDamaged, Hits.PogoDamaged, Hits.BothAttacksSameTarget,
            Hits.ContactWithoutDamage, Turned, Hits.BothSidesAndNeedleSameTarget,
            Hits.BothSidesSameTarget, legacyTurnaroundAvailable, Retriggered);
    }

    internal static void BindConfig(ConfigFile config) {
        Enabled = config.Bind("Coaching - Combat", "Sawtooth Circlet", false,
            "Coach double jump and float strikes, pogo cancels, retriggers and version-aware turnarounds using confirmed target damage.");
        legacyTurnaroundAvailable = SawtoothEvaluation.LegacyTurnaroundAvailable(Application.version);
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!Enabled.Value) return;
        ObserveFacing(hero);
        FinishInactiveEffect();
        FinishBlockedRetrigger();
    }

    internal static void LateUpdate(HeroController hero) {
        if (!Enabled.Value) return;
        ObserveFacing(hero);
        FinishInactiveEffect();
        FinishBlockedRetrigger();
    }

    internal static void OnDownAttack(HeroController hero) {
        if (!Enabled.Value || !TechniqueCoach.CanObserve(hero)) return;
        var now = CoachTime.Now;
        lastDownAttack = now;
        MarkPogo(active, now);
        MarkPogo(pending, now);
    }

    internal static void OnEnterState(Fsm fsm, FsmState state) {
        if (!Enabled.Value || !IsCircletFsm(fsm)) return;
        var hero = HeroController.UnsafeInstance;
        if (!TechniqueCoach.CanObserve(hero)) return;
        var effect = fsm.GameObject;

        if (state.Name == "Pause") {
            FinishInactiveEffect();
            if (active?.Effect == effect) FinishActive();
            pending = active == first ? second : first;
            pending.Clear();
            pending.Effect = effect;
            pending.Started = CoachTime.Now;
            pending.Trigger = effect.name.StartsWith("Tool_brolly_spike_dj", StringComparison.Ordinal)
                ? CircletTrigger.DoubleJump : CircletTrigger.Float;
            pending.FacingRight = hero.cState.facingRight;
            pending.Retriggered = lastEffectEnded is { } ended
                && (pending.Started - ended).Milliseconds is >= 0 and <= 1200;
            if (pending.Retriggered) pending.PreviousEffectEnded = lastEffectEnded;
            // Jump and down attack can execute in either order in one update.
            if (lastDownAttack?.Frame == pending.Started.Frame) pending.PogoStarted = lastDownAttack;
        } else if (state.Name == "Deactivate" && pending?.Effect == effect) {
            blockedRetrigger = pending.Started;
            blockingEffect = fsm.Variables.FindFsmGameObject("Slasher")?.Value;
            if (blockingEffect == null) {
                CoachFeedback.Report("sawtooth-retrigger", "Circlet retrigger", CoachVerdict.Almost,
                    "The previous slash was still active. Reopen the cloak after it ends.");
                blockedRetrigger = null;
            }
            pending.Clear();
            pending = null;
        }
    }

    internal static void OnCooldownChecked(Fsm fsm, FsmState state) {
        if (!Enabled.Value || state.Name != "Check" || !IsCircletFsm(fsm)
            || pending?.Effect != fsm.GameObject || fsm.ActiveStateName != "Check"
            || !fsm.GameObject.activeInHierarchy) return;
        if (!TechniqueCoach.CanObserve(HeroController.UnsafeInstance)) return;
        FinishActive();
        active = pending;
        pending = null;
    }

    internal static void OnDamage(HealthManager target, HitInstance hit, int healthBefore) {
        if (!Enabled.Value || active == null && pending == null || hit.Source == null) return;
        var hero = HeroController.UnsafeInstance;
        if (!TechniqueCoach.CanObserve(hero)) return;
        int damage = Math.Max(0, healthBefore - target.hp);
        int targetId = target.GetInstanceID();

        if (hit.RepresentingTool == GlobalSettings.Gameplay.BrollySpikeTool) {
            var attempt = pending?.Owns(hit.Source) == true ? pending
                : active?.Owns(hit.Source) == true ? active : null;
            if (attempt == null) return;
            attempt.Hits.RecordCirclet(targetId, damage, FindSide(attempt, hit.Source.transform));
            return;
        }

        if (!hit.IsNailDamage || !hit.Source.transform.IsChildOf(hero.transform)) return;
        bool pogo = IsPogoSource(hero, hit.Source);
        RecordNeedleHit(active, targetId, damage, pogo);
        RecordNeedleHit(pending, targetId, damage, pogo);
    }

    internal static void Reset() {
        active = pending = null;
        first.Clear();
        second.Clear();
        lastDownAttack = lastEffectEnded = blockedRetrigger = null;
        blockingEffect = null;
    }

    private static bool IsCircletFsm(Fsm fsm) =>
        fsm.Name == "brolly_spike_cooldown_check" && fsm.GameObject != null
        && fsm.GameObject.name.StartsWith("Tool_brolly_spike", StringComparison.Ordinal);

    private static void MarkPogo(Attempt? attempt, CoachTime now) {
        if (attempt?.Effect == null || !attempt.Effect.activeInHierarchy) return;
        attempt.PogoStarted ??= now;
    }

    private static void ObserveFacing(HeroController hero) {
        if (active != null) active.Turned |= active.FacingRight != hero.cState.facingRight;
        if (pending != null) pending.Turned |= pending.FacingRight != hero.cState.facingRight;
    }

    private static void FinishInactiveEffect() {
        if (active != null && (active.Effect == null || !active.Effect.activeInHierarchy)) FinishActive();
        if (pending != null && (pending.Effect == null || !pending.Effect.activeInHierarchy)) {
            pending.Clear();
            pending = null;
        }
    }

    private static void FinishActive() {
        if (active == null) return;
        var outcome = SawtoothEvaluation.Evaluate(active.Evidence);
        string detail = active.PogoStarted is { } pogo
            ? $"Pogo began {CoachFeedback.FormatInterval(pogo - active.Started)} after the cloak opened"
            : $"{active.Hits.CircletDamage} circlet damage recorded";
        if (active.PreviousEffectEnded is { } ended)
            detail = CoachFeedback.FormatDelay("Cloak", (active.Started - ended).NonNegative) + ". " + detail;
        CoachFeedback.Report("sawtooth", outcome.Name, outcome.Verdict, outcome.Correction, detail);
        lastEffectEnded = CoachTime.Now;
        active.Clear();
        active = null;
    }

    private static void FinishBlockedRetrigger() {
        if (blockedRetrigger is not { } attempted || blockingEffect != null && blockingEffect.activeInHierarchy) return;
        var early = CoachTime.Now - attempted;
        CoachFeedback.Report("sawtooth-retrigger", "Circlet retrigger", CoachVerdict.Almost,
            "The previous slash was still active. Reopen the cloak after it ends.",
            $"Cloak reopened {CoachFeedback.FormatInterval(early)} before the previous slash ended");
        blockedRetrigger = null;
        blockingEffect = null;
    }

    private static CircletSide FindSide(Attempt attempt, Transform source) {
        for (var current = source; current != null && current.gameObject != attempt.Effect; current = current.parent) {
            if (current.name == "Damager L") return CircletSide.Left;
            if (current.name == "Damager R") return CircletSide.Right;
        }
        return CircletSide.Unknown;
    }

    private static bool IsPogoSource(HeroController hero, GameObject source) =>
        hero.downSlashDamager != null && source == hero.downSlashDamager.gameObject
        || hero.altDownSlashDamager != null && source == hero.altDownSlashDamager.gameObject
        || hero.currentDownspike != null && source.transform.IsChildOf(hero.currentDownspike.transform);

    private static void RecordNeedleHit(Attempt? attempt, int targetId, int damage, bool pogo) {
        if (attempt == null) return;
        if (!pogo || attempt.PogoStarted.HasValue) attempt.Hits.RecordNeedle(targetId, damage, pogo);
    }
}

[HarmonyPatch]
internal static class SawtoothPatches {
    [HarmonyPostfix, HarmonyPatch(typeof(Fsm), nameof(Fsm.EnterState), typeof(FsmState))]
    private static void CooldownChecked(Fsm __instance, FsmState state) {
        try { SawtoothDetector.OnCooldownChecked(__instance, state); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
    private static void BeforeDamage(HealthManager __instance, out int __state) => __state = __instance.hp;

    [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.TakeDamage))]
    private static void AfterDamage(HealthManager __instance, HitInstance hitInstance, int __state) {
        try { SawtoothDetector.OnDamage(__instance, hitInstance, __state); }
        catch (Exception e) { Log.Error(e); }
    }
}
