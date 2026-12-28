using System;
using System.Collections.Generic;
using Silksong.AssetHelper.ManagedAssets;
using SpeedrunGym.Configuration;
using SpeedrunGym.Game;
using UnityEngine;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Tools;

internal enum TargetPlacement { Ready, NoHero, Blocked }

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

    internal event Action? PlacementChanged;

    internal TargetPlacement Placement => CheckPlacement(HeroController.UnsafeInstance, SceneManager.GetActiveScene());
    internal bool CanRemove => pending != null || targets.Exists(static target => target);

    internal static bool SupportsContact(DummyContactDamage mode) => mode switch {
        DummyContactDamage.Off or DummyContactDamage.Damage => true,
        DummyContactDamage.EffectOnly => TargetContact.SupportsHitEffects,
        _ => false
    };

    internal DummyContactDamage? Contact {
        get {
            if (targets.Count == 0) return null;
            var mode = settings.ContactDamage.Value;
            return SupportsContact(mode) ? mode : DummyContactDamage.Off;
        }
    }

    /// <summary>
    /// Returns true if the dummy was placed or queued. Leaving the room cancels a queued request.
    /// </summary>
    internal bool Spawn() {
        var hero = HeroController.UnsafeInstance;
        var scene = SceneManager.GetActiveScene();
        if (CheckPlacement(hero, scene) != TargetPlacement.Ready) return false;

        var request = reed.Load();
        if (request.IsDone) return Place(request, hero, scene);

        pending = completed => {
            pending = null;
            Place(completed, hero, scene);
            PlacementChanged?.Invoke();
        };
        request.Completed += pending;
        return true;
    }

    private TargetPlacement CheckPlacement(HeroController hero, Scene scene) {
        if (!hero) return TargetPlacement.NoHero;
        if (disposed || !host || pending != null || !hero.isActiveAndEnabled || !scene.IsValid() || !scene.isLoaded)
            return TargetPlacement.Blocked;
        return hero.cState is { transitioning: false, dead: false, hazardDeath: false, hazardRespawning: false,
            isInCutsceneMovement: false } ? TargetPlacement.Ready : TargetPlacement.Blocked;
    }

    private bool Place(AsyncOperationHandle<GameObject> request, HeroController hero, Scene scene) {
        if (hero != HeroController.UnsafeInstance || scene != SceneManager.GetActiveScene() ||
            CheckPlacement(hero, scene) != TargetPlacement.Ready) return false;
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
        if (entry != settings.TakeKnockback) return;
        foreach (var target in targets)
            if (target) target.SetKnockback(settings.TakeKnockback.Value);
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
