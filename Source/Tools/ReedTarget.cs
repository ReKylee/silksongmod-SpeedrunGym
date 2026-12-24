using SpeedrunGym.Game;
using UnityEngine;

namespace SpeedrunGym.Tools;

[RequireComponent(typeof(HealthManager), typeof(Recoil))]
internal sealed class ReedTarget : MonoBehaviour {
	private DamageHero[] contacts = [];
	private HealthManager health = null!;
	private float normalSpeed;
	private Recoil recoil = null!;

	private void LateUpdate() {
		enabled = false;
		if (health.hp < 1000) health.RefillHP();
	}

	private void OnDestroy() {
		if (health) health.TookDamage -= OnHit;
	}

	internal void Prepare(Vector2 floor) {
		gameObject.name = "Training Dummy";
		if (TryGetComponent(out ConstrainPosition position)) position.enabled = false;
		foreach (PlayMakerFSM machine in GetComponents<PlayMakerFSM>()) {
			if (machine.Fsm.Name == "Control") machine.SetState("Idle");
			machine.enabled = false;
		}

		if (TryGetComponent(out tk2dSpriteAnimator animation)) animation.enabled = false;
		foreach (PersistentBoolItem saved in GetComponentsInChildren<PersistentBoolItem>(true)) saved.enabled = false;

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
		Transform? rest = transform.Find("Rest Collider");
		if (!rest || !rest.TryGetComponent(out BoxCollider2D shape)) return 0;
		Vector2 foot = shape.offset - Vector2.up * (shape.size.y * .5f);
		return transform.position.y - rest.TransformPoint(foot).y;
	}

	internal void Apply(DummyContactDamage damage, bool knockback) {
		recoil.SetRecoilSpeed(knockback ? normalSpeed : 0);
		foreach (var contact in contacts)
			if (contact)
				contact.enabled = damage != DummyContactDamage.Off;
	}

	// Leave the HP change visible to hit observers until the damage callbacks have returned.
	private void OnHit() => enabled = true;
}
