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

    internal bool Any => targets.Count != 0;

    internal void Spawn() {
        if (disposed || pending != null) return;
        var hero = HeroController.UnsafeInstance;
        var scene = SceneManager.GetActiveScene();
        if (!CanPlace(hero, scene)) return;

        var request = reed.Load();
        if (request.IsDone) {
            Place(request, hero, scene);
            return;
        }

        pending = completed => {
            pending = null;
            Place(completed, hero, scene);
        };
        request.Completed += pending;
    }

    private static bool CanPlace(HeroController hero, Scene scene) =>
        hero && hero == HeroController.UnsafeInstance && hero.isActiveAndEnabled
        && hero.cState is { transitioning: false, dead: false, hazardDeath: false }
        && scene.IsValid() && scene.isLoaded && scene == SceneManager.GetActiveScene();

    private void Place(AsyncOperationHandle<GameObject> request, HeroController hero, Scene scene) {
        if (disposed || !host || !CanPlace(hero, scene)) return;
        if (request.Status != AsyncOperationStatus.Succeeded || !request.Result) {
            reed.Unload();
            Log.Warning("Could not load the training reed.");
            return;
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
            target.Apply(settings.ContactDamage.Value, settings.TakeKnockback.Value);
            targets.Add(target);
        }
        catch (Exception error) {
            if (instance) Object.Destroy(instance);
            Log.Error("Could not place the training reed", error);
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

    internal void ApplySettings() {
        foreach (var target in targets)
            if (target) target.Apply(settings.ContactDamage.Value, settings.TakeKnockback.Value);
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
