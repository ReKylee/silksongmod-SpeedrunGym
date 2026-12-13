using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Configuration;
using HarmonyLib;
using Silksong.AssetHelper.ManagedAssets;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace SpeedrunGym.Source;

public enum DummyContactDamage {
    Off,
    EffectOnly,
    Damage,
}

[RequireComponent(typeof(HealthManager))]
public sealed class TrainingDummyBehaviour : MonoBehaviour {
    private const int Hp = 10000;
    private const int RefillBelowHp = 1000;

    private DamageHero[] damageHeroes = [];
    private float defaultRecoilSpeed;
    private HealthManager healthManager = null!;
    private Recoil recoil = null!;

    internal float GroundOffset { get; private set; }

    private void Awake() {
        healthManager = GetComponent<HealthManager>();
        healthManager.AddHP(Hp, Hp);
        recoil = GetComponent<Recoil>();
        defaultRecoilSpeed = recoil.RecoilSpeedBase;
        gameObject.name = "Training Dummy";

        if (TryGetComponent<ConstrainPosition>(out var constraint)) constraint.enabled = false;

        var stateMachines = GetComponents<PlayMakerFSM>();
        foreach (var stateMachine in stateMachines) {
            if (stateMachine.Fsm.Name != "Control") continue;
            stateMachine.SetState("Idle");
            break;
        }
        foreach (var stateMachine in stateMachines)
            stateMachine.enabled = false;

        if (TryGetComponent<tk2dSpriteAnimator>(out var animator)) animator.enabled = false;
        foreach (var persistent in GetComponentsInChildren<PersistentBoolItem>(true))
            persistent.enabled = false;
        damageHeroes = GetComponentsInChildren<DamageHero>(true);

        var restTransform = transform.Find("Rest Collider");
        if (restTransform && restTransform.TryGetComponent<BoxCollider2D>(out var rest)) {
            var bottom = restTransform.TransformPoint(new Vector3(rest.offset.x, rest.offset.y - rest.size.y * 0.5f));
            GroundOffset = transform.position.y - bottom.y;
        }
    }

    private void Update() {
        if (healthManager.hp < RefillBelowHp) healthManager.RefillHP();
    }

    public void SetContactDamage(DummyContactDamage mode) {
        foreach (var damageHero in damageHeroes)
            if (damageHero) damageHero.enabled = mode != DummyContactDamage.Off;
    }

    public void SetTakesKnockback(bool value) {
        recoil.SetRecoilSpeed(value ? defaultRecoilSpeed : 0f);
    }
}

public sealed class TrainingDummy : IDisposable {
    private const string Section = "Practice - Dummy";
    private const int SpawnOffset = 4;

    internal static ConfigEntry<DummyContactDamage> ContactDamage = null!;
    internal static ConfigEntry<bool> TakeKnockback = null!;
    private ConfigEntry<KeyboardShortcut> spawnDummyShortcut = null!;
    private ConfigEntry<KeyboardShortcut> despawnDummiesShortcut = null!;
    internal ConfigEntry<KeyboardShortcut> SpawnShortcut => spawnDummyShortcut;
    internal ConfigEntry<KeyboardShortcut> ClearShortcut => despawnDummiesShortcut;

    private readonly List<TrainingDummyBehaviour> spawnedDummies = [];
    private readonly ManagedAsset<GameObject> trainingDummyAsset = ManagedAsset<GameObject>.FromSceneAsset(
        "Song_25",
        "Black Thread States/Normal World/Song Reed Grand (2)");
    private IEnumerator? pendingSpawn;
    private MonoBehaviour? coroutineOwner;
    private int spawnGeneration;
    private int terrainMask;
    private bool configBound;
    private bool disposed;

    internal static DummyContactDamage ContactDamageMode => ContactDamage.Value;

    internal void BindConfig(ConfigFile config) {
        spawnDummyShortcut = config.Bind(Section,
            "Spawn dummy shortcut", KeyboardShortcut.Empty,
            "Spawn a reed beside Hornet for target practice.");
        despawnDummiesShortcut = config.Bind(Section,
            "Clear dummies shortcut", KeyboardShortcut.Empty,
            "Remove spawned dummies and cancel a pending spawn.");
        ContactDamage = config.Bind(Section,
            "Contact damage", DummyContactDamage.EffectOnly,
            "Off disables contact. EffectOnly keeps hit reactions without losing health. Damage allows normal contact damage.");
        TakeKnockback = config.Bind(Section,
            "Dummy knockback", false,
            "Allow hits to push the dummy.");
        ContactDamage.SettingChanged += OnContactDamageChanged;
        TakeKnockback.SettingChanged += OnTakeKnockbackChanged;
        configBound = true;
        terrainMask = LayerMask.GetMask("Terrain");
    }

    private void OnContactDamageChanged(object sender, EventArgs args) {
        PruneDestroyed();
        foreach (var dummy in spawnedDummies)
            dummy.SetContactDamage(ContactDamage.Value);
    }

    private void OnTakeKnockbackChanged(object sender, EventArgs args) {
        PruneDestroyed();
        foreach (var dummy in spawnedDummies)
            dummy.SetTakesKnockback(TakeKnockback.Value);
    }

    internal void Spawn() {
        if (disposed || pendingSpawn != null) return;
        var hero = HeroController.UnsafeInstance;
        var scene = SceneManager.GetActiveScene();
        if (!CanSpawn(hero, scene)) return;

        coroutineOwner = SpeedrunGymPlugin.Instance;
        if (!coroutineOwner) return;
        var routine = InstantiateTrainingDummy(hero!, scene, spawnGeneration);
        pendingSpawn = routine;
        try {
            coroutineOwner.StartCoroutine(routine);
        } catch {
            CancelPendingSpawns();
            throw;
        }
    }

    private IEnumerator InstantiateTrainingDummy(HeroController hero, Scene scene, int generation) {
        try {
            trainingDummyAsset.Load();
            yield return trainingDummyAsset.Handle;
            if (disposed || generation != spawnGeneration || !CanSpawn(hero, scene)) yield break;
            if (!trainingDummyAsset.IsLoaded) {
                Log.Warning("Training dummy asset did not load.");
                yield break;
            }

            GameObject? go = null;
            try {
                go = trainingDummyAsset.InstantiateAsset();
                var dummy = go.AddComponent<TrainingDummyBehaviour>();
                dummy.SetContactDamage(ContactDamage.Value);
                dummy.SetTakesKnockback(TakeKnockback.Value);

                float spawnX = hero.transform.position.x + (hero.cState.facingRight ? SpawnOffset : -SpawnOffset);
                float groundY = hero.transform.position.y;
                var ground = Physics2D.Raycast(new Vector2(spawnX, groundY), Vector2.down, 30f, terrainMask);
                if (ground.collider) groundY = ground.point.y;
                go.transform.position = new Vector3(spawnX, groundY + 0.01f + dummy.GroundOffset, go.transform.position.z);
                spawnedDummies.Add(dummy);
            } catch (Exception exception) {
                if (go) Object.Destroy(go);
                Log.Error("Could not spawn training dummy", exception);
            }
        } finally {
            if (generation == spawnGeneration) {
                pendingSpawn = null;
                coroutineOwner = null;
            }
        }
    }

    private static bool CanSpawn(HeroController? hero, Scene scene) =>
        hero && hero == HeroController.UnsafeInstance && hero!.isActiveAndEnabled
        && !hero.cState.transitioning && !hero.cState.dead && !hero.cState.hazardDeath
        && scene.IsValid() && scene.isLoaded && scene == SceneManager.GetActiveScene();

    internal void CancelPendingSpawns() {
        spawnGeneration++;
        var routine = pendingSpawn;
        var owner = coroutineOwner;
        pendingSpawn = null;
        coroutineOwner = null;
        if (routine == null) return;
        if (owner) owner!.StopCoroutine(routine);
        (routine as IDisposable)?.Dispose();
    }

    internal void OnSceneLoaded() {
        CancelPendingSpawns();
        PruneDestroyed();
    }

    private void PruneDestroyed() {
        for (int i = spawnedDummies.Count - 1; i >= 0; i--)
            if (!spawnedDummies[i]) spawnedDummies.RemoveAt(i);
    }

    internal void DespawnAll() {
        CancelPendingSpawns();
        foreach (var dummy in spawnedDummies) {
            if (!dummy) continue;
            dummy.gameObject.SetActive(false);
            Object.Destroy(dummy.gameObject);
        }
        spawnedDummies.Clear();
    }

    internal void LateUpdate() {
        if (disposed) return;
        if (despawnDummiesShortcut.Value.IsDown()) DespawnAll();
        else if (spawnDummyShortcut.Value.IsDown()) Spawn();
    }

    public void Dispose() {
        if (disposed) return;
        disposed = true;
        if (configBound) {
            ContactDamage.SettingChanged -= OnContactDamageChanged;
            TakeKnockback.SettingChanged -= OnTakeKnockbackChanged;
            configBound = false;
        }
        DespawnAll();
        trainingDummyAsset.Unload();
        GC.SuppressFinalize(this);
    }
}

[HarmonyPatch]
internal static class TrainingDummyPatches {
    [HarmonyPrefix]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeDamage))]
    private static void PreventTakeDamage(HeroController __instance, GameObject go, bool ___takeNoDamage, ref bool? __state) {
        if (TrainingDummy.ContactDamageMode != DummyContactDamage.EffectOnly) return;
        if (!go || !go.GetComponentInParent<TrainingDummyBehaviour>()) return;
        __state = ___takeNoDamage;
        if (!___takeNoDamage) __instance.SetTakeNoDamage();
    }

#pragma warning disable HARMONIZE004 // Harmonize 1.0.6 does not recognize HarmonyFinalizer.
    [HarmonyFinalizer]
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeDamage))]
    private static void RestoreTakeNoDamage(HeroController __instance, bool ___takeNoDamage, bool? __state) {
        if (__state is not { } original || !__instance || ___takeNoDamage == original) return;
        if (original) __instance.SetTakeNoDamage();
        else __instance.EndTakeNoDamage();
    }
#pragma warning restore HARMONIZE004
}

[HarmonyPatch]
internal static class DummyContactTogglePatch {
    // Early speedrun patches do not have this extra contact-damage toggle.
    private static readonly MethodBase? method = AccessTools.Method(typeof(DamageHero), "ToggleDamaged");

    [HarmonyPrepare]
    private static bool Prepare() => method is not null;

    [HarmonyTargetMethod]
    private static MethodBase TargetMethod() => method!;

    [HarmonyPrefix]
    private static bool PreventReactivation(DamageHero damageHero, bool enabled) {
        if (!enabled || TrainingDummy.ContactDamageMode != DummyContactDamage.Off) return true;
        return !damageHero || !damageHero.GetComponentInParent<TrainingDummyBehaviour>();
    }
}
