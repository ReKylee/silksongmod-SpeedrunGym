using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using SpeedrunGym.Game;

namespace SpeedrunGym.Tools;

internal sealed class EnemyTint(Settings settings) {
    private readonly int attackLayer = LayerMask.NameToLayer("Attack");
    private Dictionary<HealthManager, Enemy> active = new();
    private Dictionary<HealthManager, Enemy> next = new();
    private bool changed = true;

    internal void Update() {
        var color = settings.TintColor.Value;
        if (!settings.TintEnabled.Value || color.a <= 0 || attackLayer < 0) {
            if (active.Count != 0) Reset();
            return;
        }
        if (changed) Refresh();
        var tint = new Mix(new Color(color.r, color.g, color.b), Mathf.Clamp01(color.a));
        float now = Time.unscaledTime;
        foreach (var pair in active) {
            if (pair.Key) pair.Value.Update(now, attackLayer, tint);
            else changed = true;
        }
    }

    private void Refresh() {
        changed = false;
        foreach (var enemy in HealthManager.EnumerateActiveEnemies()) {
            if (enemy) next[enemy] = active.Remove(enemy, out var known) ? known : new Enemy(enemy);
        }
        foreach (var old in active.Values) old.Restore();
        active.Clear();
        (active, next) = (next, active);
    }

    internal void Reset() {
        foreach (var enemy in active.Values) enemy.Restore();
        active.Clear();
        changed = true;
    }

    [HarmonyPatch]
    private static class PoolHooks {
        [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.OnEnable))]
        private static void Spawn() {
            if (Runtime.Context?.Tools.Tint is { } tint) tint.changed = true;
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), nameof(HealthManager.OnDisable))]
        private static void Despawn(HealthManager __instance) {
            if (Runtime.Context?.Tools.Tint is not { } tint) return;
            if (tint.active.Remove(__instance, out var enemy)) enemy.Restore();
        }
    }

    private readonly struct Mix(Color color, float amount) {
        internal bool Matches(SpriteFlash flash) =>
            flash.ExtraMixColor.Equals(color) && flash.ExtraMixAmount.Equals(amount);

        internal void Apply(SpriteFlash flash) {
            flash.ExtraMixColor = color;
            flash.ExtraMixAmount = amount;
        }
    }

    private sealed class Enemy(HealthManager health) {
        private readonly Transform root = health.transform;
        private readonly List<Collider2D> colliders = new();
        private SpriteFlash? flash;
        private float nextRefresh;
        private Mix original;
        private Mix? applied;
        private bool yielded;

        internal void Update(float now, int attackLayer, Mix tint) {
            if (flash == null) {
                if (now < nextRefresh) return;
                applied = null;
                yielded = false;
                if (!health.TryGetComponent(out flash) || flash == null) {
                    nextRefresh = now + .5f;
                    return;
                }
            }

            if (health.isDead || Hittable(now, attackLayer)) {
                Restore();
                return;
            }

            if (yielded) return;
            if (applied is not { } previous) original = new Mix(flash.ExtraMixColor, flash.ExtraMixAmount);
            else if (!previous.Matches(flash)) {
                // Leave another writer in control until this invulnerability period ends.
                applied = null;
                yielded = true;
                return;
            }

            if (!tint.Matches(flash)) tint.Apply(flash);
            applied = tint;
        }

        private bool Hittable(float now, int attackLayer) {
            if (health.IsInvincible && health.InvincibleFromDirection == 0) return false;
            if (HasHitbox(attackLayer)) return true;
            if (now < nextRefresh) return false;
            // Only a missing hitbox needs a search for newly added colliders.
            nextRefresh = now + .5f;
            health.GetComponentsInChildren(true, colliders);
            return HasHitbox(attackLayer);
        }

        private bool HasHitbox(int attackLayer) {
            foreach (var collider in colliders) {
                if (!collider || !collider.enabled) continue;
                var target = collider.gameObject;
                if (!target.activeInHierarchy || Physics2D.GetIgnoreLayerCollision(target.layer, attackLayer)) continue;
                var body = collider.attachedRigidbody;
                if (body) {
                    if (!body.simulated) continue;
                    var owner = body.transform;
                    if (owner == root) return true;
                    // An intervening body receives hits instead of the enemy.
                    if (!root.IsChildOf(owner)) continue;
                }
                if (collider.transform.IsChildOf(root)) return true;
            }
            return false;
        }

        internal void Restore() {
            if (flash != null && applied is { } tint && tint.Matches(flash)) original.Apply(flash);
            applied = null;
            yielded = false;
        }
    }
}
