using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace SpeedrunGym.Source;

internal static class UnhittableTint {
    private const float ColliderRefreshInterval = 0.5f;
    internal static ConfigEntry<bool> Enabled = null!;
    internal static ConfigEntry<Color> TintColor = null!;

    private static int attackLayer;
    private static bool configBound;
    private static readonly Dictionary<HealthManager, EnemyTint> bindings = [];
    private static readonly List<HealthManager> staleBindings = [];
    private static readonly List<Collider2D> colliderBuffer = [];

    internal static void BindConfig(ConfigFile config) {
        attackLayer = LayerMask.NameToLayer("Attack");
        Enabled = config.Bind("Practice - Visibility",
            "Tint unhittable enemies", false,
            "Tint enemies while their active colliders or invincibility prevent a hit.");
        TintColor = config.Bind("Practice - Visibility",
            "Unhittable tint color", new Color(0.3f, 0.3f, 1f, 0.5f),
            "Color and opacity for unhittable enemies.");
        Enabled.SettingChanged += OnEnabledChanged;
        TintColor.SettingChanged += OnColorChanged;
        configBound = true;
    }

    private static void OnEnabledChanged(object sender, EventArgs args) {
        if (!Enabled.Value) ResetBindings();
    }

    private static void OnColorChanged(object sender, EventArgs args) {
        foreach (var binding in bindings.Values)
            binding.Restore();
    }

    internal static void OnSceneLoaded() => ResetBindings();

    internal static void LateUpdate() {
        if (!Enabled.Value || TintColor.Value.a <= 0f) return;

        float now = Time.unscaledTime;
        int frame = Time.frameCount;
        var tint = TintColor.Value;
        foreach (var enemy in HealthManager.EnumerateActiveEnemies()) {
            if (!enemy) continue;
            if (!bindings.TryGetValue(enemy, out var binding)) {
                binding = new EnemyTint(enemy);
                bindings.Add(enemy, binding);
            }
            binding.SeenFrame = frame;
            binding.Update(now, tint);
        }

        // Native enumeration remains authoritative, including pooled or disabled enemies.
        foreach (var pair in bindings) {
            if (pair.Value.SeenFrame == frame) continue;
            pair.Value.Restore();
            staleBindings.Add(pair.Key);
        }
        foreach (var enemy in staleBindings)
            bindings.Remove(enemy);
        staleBindings.Clear();
    }

    private static void ResetBindings() {
        foreach (var binding in bindings.Values)
            binding.Restore();
        bindings.Clear();
        staleBindings.Clear();
        colliderBuffer.Clear();
    }

    internal static void Dispose() {
        if (configBound) {
            Enabled.SettingChanged -= OnEnabledChanged;
            TintColor.SettingChanged -= OnColorChanged;
            configBound = false;
        }
        ResetBindings();
    }

    private readonly struct HitCollider {
        internal readonly Collider2D Collider;
        internal readonly bool ReachesHealthManager;

        internal HitCollider(Collider2D collider, bool reachesHealthManager) {
            Collider = collider;
            ReachesHealthManager = reachesHealthManager;
        }
    }

    private sealed class EnemyTint {
        private readonly HealthManager enemy;
        private readonly List<HitCollider> colliders = [];
        private SpriteFlash? flash;
        private float nextRefresh;
        private bool warnedNoFlash;
        private bool ownsTint;
        private bool changedElsewhere;
        private Color originalColor;
        private float originalAmount;
        private Color appliedColor;
        private float appliedAmount;

        internal int SeenFrame;

        internal EnemyTint(HealthManager enemy) => this.enemy = enemy;

        internal void Update(float now, Color tint) {
            if (now >= nextRefresh) RefreshColliders(now);
            bool unhittable = !enemy.isDead && !IsHittable();
            if (!unhittable) {
                Restore();
                changedElsewhere = false;
                return;
            }
            if (!flash) {
                if (!warnedNoFlash) {
                    warnedNoFlash = true;
                    Log.Warning($"Unhittable tint has no SpriteFlash on {enemy.name}");
                }
                return;
            }

            if (ownsTint && !HasAppliedTint()) {
                ownsTint = false;
                changedElsewhere = true;
            }
            if (changedElsewhere) return;

            if (!ownsTint) {
                originalColor = flash!.ExtraMixColor;
                originalAmount = flash.ExtraMixAmount;
                ownsTint = true;
            }
            appliedColor = new Color(tint.r, tint.g, tint.b, 1f);
            appliedAmount = Mathf.Clamp01(tint.a);
            if (HasAppliedTint()) return;
            flash!.ExtraMixColor = appliedColor;
            flash.ExtraMixAmount = appliedAmount;
        }

        private void RefreshColliders(float now) {
            nextRefresh = now + ColliderRefreshInterval;
            if (!flash) {
                enemy.TryGetComponent(out flash);
                ownsTint = false;
                changedElsewhere = false;
            }
            enemy.GetComponentsInChildren(true, colliderBuffer);
            colliders.Clear();
            foreach (var collider in colliderBuffer) {
                // HitTaker forwards a child hit only when that object has no own body.
                bool reachesHealthManager = collider.gameObject == enemy.gameObject
                    || !collider.TryGetComponent<Rigidbody2D>(out _);
                colliders.Add(new HitCollider(collider, reachesHealthManager));
            }
            colliderBuffer.Clear();
        }

        private bool IsHittable() {
            if (enemy.IsInvincible && enemy.InvincibleFromDirection == 0) return false;
            foreach (var cached in colliders) {
                var collider = cached.Collider;
                if (!collider || !cached.ReachesHealthManager || !collider.enabled
                    || !collider.gameObject.activeInHierarchy) continue;
                if (!Physics2D.GetIgnoreLayerCollision(collider.gameObject.layer, attackLayer)) return true;
            }
            return false;
        }

        private bool HasAppliedTint() => flash && flash!.ExtraMixColor.Equals(appliedColor)
            && flash.ExtraMixAmount.Equals(appliedAmount);

        internal void Restore() {
            if (!ownsTint) return;
            if (HasAppliedTint()) {
                flash!.ExtraMixColor = originalColor;
                flash.ExtraMixAmount = originalAmount;
            } else {
                // Another writer takes precedence for the rest of this unhittable period.
                changedElsewhere = true;
            }
            ownsTint = false;
        }
    }
}
