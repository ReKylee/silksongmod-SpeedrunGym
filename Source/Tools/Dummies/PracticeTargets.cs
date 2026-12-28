using System;
using System.Collections.Generic;
using Silksong.AssetHelper.ManagedAssets;
using SpeedrunGym.Game;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Tools;

/// <summary>
/// Shares the Song Reed prefab across spawns. Each request belongs to the hero and room that made it.
/// </summary>
internal sealed class PracticeTargets(MonoBehaviour host, Settings settings) : IDisposable {
    private readonly ManagedAsset<GameObject> reed = ManagedAsset<GameObject>.FromSceneAsset(
        "Song_25", "Black Thread States/Normal World/Song Reed Grand (2)");
    private readonly List<ReedTarget> targets = [];
    private readonly int terrain = LayerMask.GetMask("Terrain");
    private Action<AsyncOperationHandle<GameObject>>? pending;
    private bool disposed;

    internal bool CanSpawn => CanPlace(HeroController.UnsafeInstance, SceneManager.GetActiveScene());
    internal bool CanRemove => pending != null || targets.Exists(static target => target);
    internal DummyContactDamage? Contact => targets.Count == 0 ? null : ContactMode;

    private DummyContactDamage ContactMode => settings.ContactDamage.Value switch {
        DummyContactDamage.Damage => DummyContactDamage.Damage,
        DummyContactDamage.EffectOnly when TargetContact.SupportsHitEffects => DummyContactDamage.EffectOnly,
        _ => DummyContactDamage.Off
    };

    internal bool Spawn() {
        var hero = HeroController.UnsafeInstance;
        var scene = SceneManager.GetActiveScene();
        if (!CanPlace(hero, scene)) return false;

        var request = reed.Load();
        if (request.IsDone) return Place(request, hero, scene);

        pending = completed => {
            pending = null;
            Place(completed, hero, scene);
        };
        request.Completed += pending;
        return true;
    }

    private bool CanPlace(HeroController hero, Scene scene) =>
        !disposed && host && pending == null && hero && hero.isActiveAndEnabled
        && hero.cState is { transitioning: false, dead: false, hazardDeath: false, hazardRespawning: false,
            isInCutsceneMovement: false }
        && scene.IsValid() && scene.isLoaded;

    private bool Place(AsyncOperationHandle<GameObject> request, HeroController hero, Scene scene) {
        if (!CanPlace(hero, scene) || hero != HeroController.UnsafeInstance || scene != SceneManager.GetActiveScene())
            return false;
        if (request.Status != AsyncOperationStatus.Succeeded || !request.Result) {
            reed.Unload();
            Log.Warning("Could not load the training reed.");
            return false;
        }

        GameObject? instance = null;
        try {
            Vector2 position = ((Component)hero).transform.position;
            position.x += hero.cState.facingRight ? 4f : -4f;
            var floor = Physics2D.Raycast(position, Vector2.down, 30f, terrain);
            if (floor.collider) position.y = floor.point.y;

            instance = reed.InstantiateAsset();
            var target = instance.AddComponent<ReedTarget>();
            target.Prepare(position);
            target.SetContact(ContactMode);
            target.SetKnockback(settings.TakeKnockback.Value);
            targets.Add(target);
            return true;
        }
        catch (Exception error) {
            if (instance) Object.Destroy(instance);
            Log.Error("Could not place the training reed", error);
            return false;
        }
    }

    internal void CancelPending() {
        if (pending != null) {
            var request = reed.Handle;
            request.Completed -= pending;
            pending = null;
        }
        targets.RemoveAll(static target => !target);
    }

    internal void Changed(object entry) {
        bool contactChanged = entry == settings.ContactDamage;
        if (!contactChanged && entry != settings.TakeKnockback) return;

        // Changing knockback must not re-enable a contact temporarily disabled by Clawline.
        foreach (var target in targets) {
            if (!target) continue;
            if (contactChanged) target.SetContact(ContactMode);
            else target.SetKnockback(settings.TakeKnockback.Value);
        }
    }

    internal void DespawnAll() {
        CancelPending();
        foreach (var target in targets) {
            target.gameObject.SetActive(false);
            Object.Destroy(target.gameObject);
        }
        targets.Clear();
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        DespawnAll();
        reed.Unload();
    }
}
