using SpeedrunGym.Game;
using UnityEngine;

namespace SpeedrunGym.Tools;

/// <summary>
/// Keeps the reed's real hurtboxes and recoil so a practice hit follows the game's damage path.
/// </summary>
[RequireComponent(typeof(HealthManager), typeof(Recoil))]
internal sealed class ReedTarget : MonoBehaviour {
    private const int FullHealth = 10_000;
    private const int RefillAt = 1_000;
    private HealthManager health = null!;
    private Recoil recoil = null!;
    private float normalSpeed;
    private DamageHero[] contacts = [];

    internal void Prepare(Vector2 floor) {
        gameObject.name = "Training Dummy";
        // Awake subscribes to saves even when the component is disabled. Remove the cloned
        // items before they can write the original reed's state, including on inactive children.
        var manager = GameManager.UnsafeInstance;
        foreach (var item in GetComponentsInChildren<PersistentBoolItem>(true)) {
            item.enabled = false;
            if (manager) manager.SavePersistentObjects -= item.SaveState;
            Destroy(item);
        }

        if (TryGetComponent<ConstrainPosition>(out var constraint)) constraint.enabled = false;
        foreach (var fsm in GetComponents<PlayMakerFSM>()) {
            if (fsm.Fsm.Name == "Control") fsm.SetState("Idle");
            fsm.enabled = false;
        }
        if (TryGetComponent<tk2dSpriteAnimator>(out var animator)) animator.enabled = false;

        recoil = GetComponent<Recoil>();
        normalSpeed = recoil.RecoilSpeedBase;
        contacts = GetComponentsInChildren<DamageHero>(true);
        transform.position = new Vector3(floor.x, floor.y + FootOffset() + .01f, transform.position.z);
        health = GetComponent<HealthManager>();
        health.AddHP(FullHealth, FullHealth);
        health.TookDamage += OnHit;
        enabled = false;
    }

    private float FootOffset() {
        var rest = transform.Find("Rest Collider");
        if (!rest || !rest.TryGetComponent<BoxCollider2D>(out var shape)) return 0;
        var foot = shape.offset - Vector2.up * (shape.size.y * .5f);
        return transform.position.y - rest.TransformPoint(foot).y;
    }

    internal void SetKnockback(bool knockback) => recoil.SetRecoilSpeed(knockback ? normalSpeed : 0);

    internal void SetContact(DummyContactDamage damage) {
        foreach (var contact in contacts)
            if (contact) contact.enabled = damage != DummyContactDamage.Off;
    }

    // Damage observers still need to read the HP loss when the hit callback returns.
    private void OnHit() {
        if (health.hp < RefillAt) enabled = true;
    }

    private void LateUpdate() {
        enabled = false;
        health.AddHP(FullHealth, FullHealth);
    }

    private void OnDestroy() {
        if (health) health.TookDamage -= OnHit;
    }
}
