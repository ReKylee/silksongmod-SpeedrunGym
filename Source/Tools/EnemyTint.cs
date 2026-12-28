using System;
using System.Collections.Generic;
using HarmonyLib;
using SpeedrunGym.Configuration;
using UnityEngine;

namespace SpeedrunGym.Tools;

/// <summary>
/// Tints enemies whose colliders cannot receive an attack. Pool callbacks keep the active set current.
/// </summary>
internal sealed class EnemyTint(Settings settings) {
    private readonly int attackLayer = LayerMask.NameToLayer("Attack");
    private readonly Dictionary<HealthManager, Enemy> enemies = [];
    private readonly List<IHitResponder> responders = [];
    private bool tracking;

    [HarmonyPatch]
    private static class PoolCallbacks {
        internal static event Action<HealthManager>? Enabled, Disabled;

        [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), "OnEnable")]
        private static void Spawned(HealthManager __instance) => Enabled?.Invoke(__instance);

        [HarmonyPostfix, HarmonyPatch(typeof(HealthManager), "OnDisable")]
        private static void Despawned(HealthManager __instance) => Disabled?.Invoke(__instance);
    }

    private void Track(HealthManager health) {
        if (health && health.isActiveAndEnabled) enemies.TryAdd(health, new Enemy(responders));
    }

    private void Untrack(HealthManager health) {
        if (enemies.Remove(health, out var enemy)) enemy.Restore();
    }

    /// <summary>
    /// Samples current invulnerability and collider state after the game's animation updates.
    /// </summary>
    internal void Update() {
        var color = settings.TintColor.Value;
        if (!settings.TintEnabled.Value || color.a <= 0 || attackLayer < 0) {
            Reset();
            return;
        }

        if (!tracking) {
            PoolCallbacks.Enabled += Track;
            PoolCallbacks.Disabled += Untrack;
            tracking = true;
            foreach (var health in HealthManager.EnumerateActiveEnemies()) Track(health);
        }

        var tint = new Mix(new Color(color.r, color.g, color.b), Mathf.Clamp01(color.a));
        float now = Time.unscaledTime;
        foreach (var pair in enemies)
            if (pair.Key) pair.Value.Update(pair.Key, now, attackLayer, tint);
    }

    internal void Reset() {
        if (!tracking) return;
        PoolCallbacks.Enabled -= Track;
        PoolCallbacks.Disabled -= Untrack;
        tracking = false;
        foreach (var enemy in enemies.Values) enemy.Restore();
        enemies.Clear();
    }

    private readonly record struct Mix(Color Color, float Amount) {
        internal static Mix Read(SpriteFlash flash) => new(flash.ExtraMixColor, flash.ExtraMixAmount);

        internal void Apply(SpriteFlash flash) {
            flash.ExtraMixColor = Color;
            flash.ExtraMixAmount = Amount;
        }
    }

    private sealed class Enemy(List<IHitResponder> responders) {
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
            for (int i = colliders.Count - 1; i >= 0; i--)
                if (!Hits(health, colliders[i].gameObject)) colliders.RemoveAt(i);
        }

        // Children can block hits travelling up the hierarchy or forward damage to this health pool.
        private bool Hits(HealthManager health, GameObject target) {
            if (target == health.gameObject) return true;
            try {
                HitTaker.GetHitResponders(responders, target, null);
                foreach (var responder in responders)
                    if (responder is HealthManager receiver && (receiver == health || receiver.SendDamageTo == health))
                        return true;
                return false;
            }
            finally { responders.Clear(); }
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
