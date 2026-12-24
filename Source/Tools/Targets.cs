using System;
using System.Collections;
using System.Collections.Generic;
using Silksong.AssetHelper.ManagedAssets;
using UnityEngine;
using UnityEngine.SceneManagement;
using SpeedrunGym.Game;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Tools;

internal sealed class PracticeTargets(MonoBehaviour host, Settings settings) : IDisposable {
    private readonly ManagedAsset<GameObject> reed = ManagedAsset<GameObject>.FromSceneAsset(
        "Song_25", "Black Thread States/Normal World/Song Reed Grand (2)");
    private readonly List<ReedTarget> targets = [];
    private readonly int terrain = LayerMask.GetMask("Terrain");
    private IEnumerator? loading;
    private bool disposed;

    internal void Spawn() {
        if (disposed || loading != null) return;
        var hero = HeroController.UnsafeInstance;
        var scene = SceneManager.GetActiveScene();
        if (!CanPlace(hero, scene)) return;
        loading = Load(hero, scene);
        try { host.StartCoroutine(loading); }
        catch {
            CancelPending();
            throw;
        }
    }

    private static bool CanPlace(HeroController hero, Scene scene) =>
        hero && hero == HeroController.UnsafeInstance && hero.isActiveAndEnabled
        && !hero.cState.transitioning && !hero.cState.dead && !hero.cState.hazardDeath
        && scene.IsValid() && scene.isLoaded && scene == SceneManager.GetActiveScene();

    private IEnumerator Load(HeroController hero, Scene scene) {
        try {
            if (!reed.IsLoaded) {
                reed.Load();
                yield return reed.Handle;
            }
            if (disposed || !CanPlace(hero, scene)) yield break;
            if (reed.IsLoaded) Place(hero);
            else Log.Warning("Could not load the training reed.");
        }
        finally {
            loading = null;
        }
    }

    private void Place(HeroController hero) {
        Vector2 origin = hero.transform.position;
        origin.x += hero.cState.facingRight ? 4f : -4f;
        var floor = Physics2D.Raycast(origin, Vector2.down, 30f, terrain);
        if (floor.collider) origin.y = floor.point.y;

        GameObject? instance = null;
        try {
            instance = reed.InstantiateAsset();
            var target = instance.AddComponent<ReedTarget>();
            target.Prepare(origin);
            target.Apply(settings.ContactDamage.Value, settings.TakeKnockback.Value);
            targets.Add(target);
        }
        catch (Exception e) {
            if (instance) Object.Destroy(instance);
            Log.Error("Could not place the training reed", e);
        }
    }

    internal void CancelPending() {
        if (loading is { } operation) {
            loading = null;
            if (host) host.StopCoroutine(operation);
            (operation as IDisposable)?.Dispose();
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
        GC.SuppressFinalize(this);
    }
}
