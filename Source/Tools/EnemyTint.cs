using System.Collections.Generic;
using HarmonyLib;
using SpeedrunGym.Game;
using UnityEngine;

namespace SpeedrunGym.Tools;

/// <summary>
/// Tints enemies whose colliders cannot receive an attack. Pool callbacks keep the active set current.
/// </summary>
internal sealed class EnemyTint(Settings settings) {
    private readonly int attackLayer = LayerMask.NameToLayer("Attack");
    private readonly Dictionary<HealthManager, Enemy> enemies = [];
    private bool tracking;

    [HarmonyPatch]
    private static class PoolCallbacks {
        [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), "OnEnable")]
        private static void Spawned(HealthManager __instance) {
            var tint = PracticeTools.Active?.Tint;
            if (tint is { tracking: true } && __instance.isActiveAndEnabled)
                tint.enemies.TryAdd(__instance, new Enemy());
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), "OnDisable")]
        private static void Despawned(HealthManager __instance) {
            if (PracticeTools.Active?.Tint.enemies.Remove(__instance, out var enemy) == true)
                enemy.Restore();
        }
    }

    /// <summary>
    /// Samples current invulnerability and collider state after the game's animation updates.
    /// </summary>
    internal void Update() {
        var color = settings.TintColor.Value;
        if (!settings.TintEnabled.Value || color.a <= 0 || attackLayer < 0) {
            if (tracking) Reset();
            return;
        }

        if (!tracking) {
            foreach (var health in HealthManager.EnumerateActiveEnemies())
                if (health) enemies.TryAdd(health, new Enemy());
            tracking = true;
        }

        var tint = new Mix(new Color(color.r, color.g, color.b), Mathf.Clamp01(color.a));
        float now = Time.unscaledTime;
        foreach (var pair in enemies)
            if (pair.Key) pair.Value.Update(pair.Key, now, attackLayer, tint);
    }

    internal void Reset() {
        foreach (var enemy in enemies.Values) enemy.Restore();
        enemies.Clear();
        tracking = false;
    }

    private readonly record struct Mix(Color Color, float Amount) {
        internal static Mix Read(SpriteFlash flash) => new(flash.ExtraMixColor, flash.ExtraMixAmount);

        internal void Apply(SpriteFlash flash) {
            flash.ExtraMixColor = Color;
            flash.ExtraMixAmount = Amount;
        }
    }

    private sealed class Enemy {
        private readonly List<Collider2D> colliders = [];
        private SpriteFlash? flash;
        private float nextRefresh;
        private Mix original;
        private Mix? applied;
        private bool yielded;

        internal void Update(HealthManager health, float now, int attackLayer, Mix tint) {
            if (health.isDead) {
                Restore();
                return;
            }
            if (now >= nextRefresh) {
                nextRefresh = now + .5f;
                Refresh(health);
            }
            if (flash == null) return;

            if (Hittable(health, attackLayer)) {
                Restore();
                return;
            }

            if (yielded) return;
            var current = Mix.Read(flash);
            if (applied is not { } previous) original = current;
            else if (current != previous) {
                // Another effect owns the flash until this invulnerability period ends.
                applied = null;
                yielded = true;
                return;
            }

            if (tint != current) tint.Apply(flash);
            applied = tint;
        }

        private void Refresh(HealthManager health) {
            if (flash == null) {
                applied = null;
                yielded = false;
                if (!health.TryGetComponent(out flash)) return;
            }

            health.GetComponentsInChildren(true, colliders);
            for (int i = colliders.Count - 1; i >= 0; i--) {
                // A nested rigidbody receives hits independently of the parent's health pool.
                var body = colliders[i].attachedRigidbody;
                if (body && body.gameObject != health.gameObject && body.transform.IsChildOf(health.transform))
                    colliders.RemoveAt(i);
            }
        }

        private bool Hittable(HealthManager health, int attackLayer) {
            if (health.IsInvincible && health.InvincibleFromDirection == 0) return false;
            foreach (var collider in colliders) {
                if (!collider || !collider.isActiveAndEnabled) continue;
                var body = collider.attachedRigidbody;
                if (body && !body.simulated) continue;
                if (!Physics2D.GetIgnoreLayerCollision(collider.gameObject.layer, attackLayer)) return true;
            }
            return false;
        }

        internal void Restore() {
            if (flash != null && applied is { } tint && Mix.Read(flash) == tint) original.Apply(flash);
            applied = null;
            yielded = false;
        }
    }
}
