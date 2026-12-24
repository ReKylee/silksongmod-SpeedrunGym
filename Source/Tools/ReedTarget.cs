using UnityEngine;
using SpeedrunGym.Game;

namespace SpeedrunGym.Tools;

[RequireComponent(typeof(HealthManager), typeof(Recoil))]
internal sealed class ReedTarget : MonoBehaviour {
    private HealthManager health = null!;
    private Recoil recoil = null!;
    private float normalSpeed;
    private DamageHero[] contacts = [];

    internal void Prepare(Vector2 floor) {
        gameObject.name = "Training Dummy";
        if (TryGetComponent<ConstrainPosition>(out var position)) position.enabled = false;
        foreach (var machine in GetComponents<PlayMakerFSM>()) {
            if (machine.Fsm.Name == "Control") machine.SetState("Idle");
            machine.enabled = false;
        }
        if (TryGetComponent<tk2dSpriteAnimator>(out var animation)) animation.enabled = false;
        foreach (var saved in GetComponentsInChildren<PersistentBoolItem>(true)) saved.enabled = false;

        recoil = GetComponent<Recoil>();
        normalSpeed = recoil.RecoilSpeedBase;
        contacts = GetComponentsInChildren<DamageHero>(true);
        transform.position = new Vector3(floor.x, floor.y + FootOffset() + .01f, transform.position.z);
        health = GetComponent<HealthManager>();
        health.AddHP(10000, 10000);
        health.TookDamage += OnHit;
        enabled = false;
    }

    private float FootOffset() {
        var rest = transform.Find("Rest Collider");
        if (!rest || !rest.TryGetComponent<BoxCollider2D>(out var shape)) return 0;
        var foot = shape.offset - Vector2.up * (shape.size.y * .5f);
        return transform.position.y - rest.TransformPoint(foot).y;
    }

    internal void Apply(DummyContactDamage damage, bool knockback) {
        recoil.SetRecoilSpeed(knockback ? normalSpeed : 0);
        foreach (var contact in contacts)
            if (contact) contact.enabled = damage != DummyContactDamage.Off;
    }

    // Leave the HP change visible to hit observers until the damage callbacks have returned.
    private void OnHit() => enabled = true;

    private void LateUpdate() {
        enabled = false;
        if (health.hp < 1000) health.RefillHP();
    }

    private void OnDestroy() {
        if (health) health.TookDamage -= OnHit;
    }
}
