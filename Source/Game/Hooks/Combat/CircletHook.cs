using System;
using System.Collections.Generic;
using HarmonyLib;
using R3;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class CircletHook {
    internal static readonly Hook<Circlet> Started = new(ReleaseIfIdle);
    internal static readonly Hook<CircletEnd> Ended = new(ReleaseIfIdle);

    private static void ReleaseIfIdle() {
        if (!Started.HasObservers && !Ended.HasObservers) Reset();
    }

    // The cloak can spawn a second slash one frame before the cooldown check rejects it.
    private static readonly Dictionary<Fsm, Effect> effects = new();

    private sealed class Effect(Circlet start, HeroController hero) : IDisposable {
        internal readonly Circlet Start = start;
        internal readonly HeroController Hero = hero;
        internal readonly Dictionary<int, Strike> Targets = new();
        internal bool Confirmed;
        internal bool Turned;
        internal int Damage;
        internal Strike Blocked;
        internal Slash? Swing;
        internal IDisposable? Swings;
        internal CircletEnd? BlockedRetry;
        internal void OnTurn() => Turned = true;

        public void Dispose() {
            Hero.FlippedSprite -= OnTurn;
            Swings?.Dispose();
        }
    }

    internal static void Reset() {
        foreach (var effect in effects.Values) effect.Dispose();
        effects.Clear();
    }

    [HarmonyPatch]
    private static class Patches {
        [HarmonyPostfix, HarmonyPatch(typeof(SetTag), nameof(SetTag.OnEnter))]
        private static void Tagged(SetTag __instance, bool __runOriginal) {
            if (!__runOriginal || !Started.HasObservers && !Ended.HasObservers) return;
            var fsm = __instance.Fsm;
            if (fsm.Name != "brolly_spike_cooldown_check" || __instance.tag.Value != "Brolly Spike Slash") return;

            // Pause tags the slash before it can deal damage. Check restores the tag only on success.
            if (__instance.State.Name == "Pause" && HeroController.UnsafeInstance is { } hero) {
                bool doubleJump = fsm.GameObject.name.StartsWith("Tool_brolly_spike_dj", StringComparison.Ordinal);
                var start = new Circlet(Time.timeAsDouble, doubleJump);
                var effect = new Effect(start, hero);
                if (!effects.TryAdd(fsm, effect)) return;
                hero.FlippedSprite += effect.OnTurn;
                effect.Swings = SlashHook.Swung.Events.Subscribe(effect,
                    static (swing, active) => active.Swing ??= swing,
                    static (error, _) => Log.Error(error),
                    static (completion, _) => Log.Completed(completion));
                Started.Raise(start);
            }
            else if (__instance.State.Name == "Check" && effects.TryGetValue(fsm, out var active))
                active.Confirmed = true;
        }

        [HarmonyPrefix, HarmonyPatch(typeof(PlayMakerFSM), "OnDisable")]
        private static void Disabled(Fsm ___fsm) {
            if (effects.Count == 0 || ___fsm is null || !effects.Remove(___fsm, out var effect)) return;
            effect.Dispose();
            var end = new CircletEnd(Time.timeAsDouble, effect.Start, effect.Turned, effect.Targets,
                Availability.CircletTurnaround, effect.Damage, effect.Blocked, effect.Swing, effect.BlockedRetry);

            // The cooldown FSM identifies which still-active slash blocked this particular attempt.
            if (___fsm.ActiveStateName == "Deactivate" && !effect.Start.DoubleJump) {
                var blocker = ___fsm.Variables.FindFsmGameObject("Slasher")?.Value;
                if (blocker) {
                    foreach (var pair in effects)
                        if (pair.Key.GameObject == blocker)
                            pair.Value.BlockedRetry ??= end;
                }
            }
            if (effect.Confirmed) Ended.Raise(end);
        }

        // HealthManager can route several hurtboxes to one health pool.
        private readonly record struct Health(HealthManager Owner, int Before);

        [HarmonyPrefix, HarmonyPatch(typeof(HealthManager), "TakeDamage", typeof(HitInstance))]
        private static void BeforeHit(HealthManager __instance, out Health? __state) {
            __state = null;
            if (effects.Count == 0) return;
            var owner = __instance.SendDamageTo;
            if (!owner) owner = __instance;
            __state = new Health(owner, owner.hp);
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), "TakeDamage", typeof(HitInstance))]
        private static void AfterHit(in HitInstance hitInstance, Health? __state, bool __runOriginal) {
            if (__runOriginal && __state is { } hp)
                RecordHit(hitInstance, hp.Owner, hp.Before - hp.Owner.hp);
        }

        // HealthManager.Hit sends a guarded strike here and returns without calling TakeDamage.
        // Record it before the tink callbacks can disable the slash.
        [HarmonyPrefix, HarmonyPatch(typeof(HealthManager), "Invincible", typeof(HitInstance))]
        private static void BeforeBlock(HealthManager __instance, in HitInstance hitInstance, bool __runOriginal) {
            if (__runOriginal && effects.Count != 0)
                RecordHit(hitInstance, __instance, damage: 0);
        }

        private static void RecordHit(in HitInstance hitInstance, HealthManager owner, int damage) {
            if (!hitInstance.Source) return;
            var source = hitInstance.Source.transform;
            int target = owner.GetInstanceID();
            foreach (var pair in effects) {
                var effect = pair.Value;
                Strike strike;
                if (hitInstance.RepresentingTool == GlobalSettings.Gameplay.BrollySpikeTool) {
                    if (!source.IsChildOf(pair.Key.GameObject.transform)) continue;
                    strike = source.name switch {
                        "Damager L" => Strike.Circlet | Strike.Left,
                        "Damager R" => Strike.Circlet | Strike.Right,
                        _ => Strike.Circlet
                    };
                }
                else {
                    if (!hitInstance.IsNailDamage || !source.IsChildOf(((Component)effect.Hero).transform)) continue;
                    strike = IsPogo(effect.Hero, source) ? Strike.Pogo : Strike.Needle;
                }

                if (damage <= 0) {
                    effect.Blocked |= strike;
                    continue;
                }
                if ((strike & Strike.Circlet) != 0) {
                    // An actual hit still counts when it precedes a failed cooldown check.
                    effect.Confirmed = true;
                    effect.Damage += damage;
                }
                effect.Targets.TryGetValue(target, out var previous);
                effect.Targets[target] = previous | strike;
            }
        }
    }

    // Confirm which damager connected even when the hero has already left the down attack state.
    private static readonly AccessTools.FieldRef<HeroController, DamageEnemies> downSlash =
        AccessTools.FieldRefAccess<HeroController, DamageEnemies>("downSlashDamager");
    private static readonly AccessTools.FieldRef<HeroController, DamageEnemies> altDownSlash =
        AccessTools.FieldRefAccess<HeroController, DamageEnemies>("altDownSlashDamager");
    private static readonly AccessTools.FieldRef<HeroController, Downspike> downspike =
        AccessTools.FieldRefAccess<HeroController, Downspike>("currentDownspike");

    private static bool IsPogo(HeroController hero, Transform source) =>
        downSlash(hero) is { } first && first && source == first.transform
        || altDownSlash(hero) is { } second && second && source == second.transform
        || downspike(hero) is { } spike && spike && source.IsChildOf(spike.transform);
}
