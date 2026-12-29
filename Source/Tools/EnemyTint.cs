using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SpeedrunGym.Tools;

/// <summary>
/// Tints enemies whose colliders cannot receive an attack. Pool callbacks keep the active set current.
/// </summary>
internal sealed class EnemyTint : IDisposable {
    private readonly int attackLayer = LayerMask.NameToLayer("Attack");
    private readonly Dictionary<HealthManager, Enemy> enemies = [];
    private readonly List<IHitResponder> responders = [];
    private Mix? tint;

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
    /// Start with enemies already in the room. Changing the color keeps the same subscriptions.
    /// </summary>
    internal void Configure(bool enabled, Color color) {
        bool wasActive = tint.HasValue;
        tint = enabled && color.a > 0 && attackLayer >= 0
            ? new Mix(new Color(color.r, color.g, color.b), Mathf.Clamp01(color.a))
            : null;
        if (wasActive == tint.HasValue) return;

        if (!tint.HasValue) {
            PoolCallbacks.Enabled -= Track;
            PoolCallbacks.Disabled -= Untrack;
            Reset();
            enemies.Clear();
            return;
        }
        PoolCallbacks.Enabled += Track;
        PoolCallbacks.Disabled += Untrack;
        foreach (var health in HealthManager.EnumerateActiveEnemies()) Track(health);
    }

    /// <summary>
    /// Animations can disable a collider or move it to another layer without a health event.
    /// Read the attack layer's collision mask once after animation updates.
    /// </summary>
    internal void Update() {
        if (enemies.Count == 0 || tint is not { } mix) return;
        int layers = Physics2D.GetLayerCollisionMask(attackLayer);
        float now = Time.unscaledTime;
        foreach (var pair in enemies)
            if (pair.Key) pair.Value.Update(pair.Key, now, layers, mix);
    }

    internal void Reset() {
        foreach (var enemy in enemies.Values) enemy.Reset();
    }

    public void Dispose() => Configure(false, default);

    private readonly record struct Mix(Color Color, float Amount) {
        internal static Mix Read(SpriteFlash flash) => new(flash.ExtraMixColor, flash.ExtraMixAmount);

        internal void Apply(SpriteFlash flash) {
            flash.ExtraMixColor = Color;
            flash.ExtraMixAmount = Amount;
        }
    }

    private sealed class Enemy(List<IHitResponder> responders) {
        private const float RefreshInterval = .5f;
        private Collider2D? root;
        private List<Collider2D>? others;
        private SpriteFlash? flash;
        private float nextRefresh;
        private Mix original;
        private Mix? applied;
        private bool yielded;

        internal void Update(HealthManager health, float now, int layers, Mix tint) {
            if (health.isDead) {
                Restore();
                return;
            }
            if (flash == null) {
                if (now < nextRefresh) return;
                applied = null;
                yielded = false;
                health.TryGetComponent(out flash);
                if (flash == null) {
                    nextRefresh = now + RefreshInterval;
                    return;
                }
                health.TryGetComponent(out root);
            }

            bool invincible = health.IsInvincible && health.InvincibleFromDirection == 0;
            if (!invincible && (CanHit(root, layers) || HasOtherHitbox(health, now, layers))) {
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

        // A second collider can belong to this enemy, block hits or forward them to another enemy.
        // Only inspect that hierarchy when the root collider cannot settle the question.
        private bool HasOtherHitbox(HealthManager health, float now, int layers) {
            if (others == null || now >= nextRefresh) {
                nextRefresh = now + RefreshInterval;
                others ??= [];
                health.GetComponentsInChildren(true, others);
                for (int i = others.Count - 1; i >= 0; i--)
                    if (others[i] == root || !Hits(health, others[i].gameObject)) others.RemoveAt(i);
            }
            foreach (var collider in others)
                if (CanHit(collider, layers)) return true;
            return false;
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

        private static bool CanHit(Collider2D? collider, int layers) {
            if (collider == null || !collider.isActiveAndEnabled || (layers & (1 << collider.gameObject.layer)) == 0)
                return false;
            var body = collider.attachedRigidbody;
            return !body || body.simulated;
        }

        internal void Reset() {
            Restore();
            nextRefresh = 0;
        }

        internal void Restore() {
            if (applied is { } tint && flash != null && Mix.Read(flash) == tint) original.Apply(flash);
            applied = null;
            yielded = false;
        }
    }
}
