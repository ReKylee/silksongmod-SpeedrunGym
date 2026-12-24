using HutongGames.PlayMaker;
using SpeedrunGym.Attempts;
using SpeedrunGym.Game.Input;
using SpeedrunGym.Gameplay.Skills;
using UnityEngine;

namespace SpeedrunGym.Game.Skills;

internal sealed class SpearReader(Spear spear, PlayerInputReader inputs) {
	private FsmFloat? cooldown;
	private DamageEnemies? projectile;

	private PlayMakerFSM? special;
	internal static bool IsSpear(ToolItem? tool) => tool && tool!.Usage.FsmEventName == "NEEDLE THROW";

	private bool Ready(HeroController hero, Tick now) {
		if (!ReferenceEquals(special, hero.silkSpecialFSM)) {
			special = hero.silkSpecialFSM;
			cooldown = special?.FsmVariables.FindFsmFloat("Needle Throw Cooldown");
		}

		return now.Seconds >= hero.canThrowTime && (cooldown == null || Time.time >= cooldown.Value)
												&& hero.playerData.silk >= hero.playerData.SilkSkillCost;
	}

	internal void CheckQueue(HeroController hero, Tick now) {
		bool ready = Ready(hero, now);
		ActionSample sample = inputs.SkillInput(hero, ready, false, out bool expired);
		spear.SampleCast(now, sample, !inputs.Vertical, ready && expired);
	}

	internal void BeforeThrow(HeroController hero, Tick now) {
		if (!spear.WaitingForCast) return;
		if (!IsSpear(hero.willThrowTool)) {
			spear.CancelOpening();
			return;
		}

		ActionSample input = inputs.SkillInput(hero, Ready(hero, now), true, out _);
		spear.RequestCast(now, input, inputs.Horizontal == 0, !inputs.Vertical);
	}

	internal void ToolSelection(Tick now) {
		if (spear.DirectionRejected.Observed && spear.WaitingForCast &&
			inputs.Inputs.QuickCast.At(now.Frame).Pressed && inputs.Vertical)
			spear.RejectDirection(now);
	}

	internal void OnState(HeroController hero, Fsm fsm, string state, Tick now) {
		if (!spear.Observed) return;
		switch (state) {
			case "N Throw Start":
				spear.BeginCast(now, hero.animCtrl.IsPlayingTurn());
				if (spear.Contact.Observed) BindProjectile(fsm);
				break;
			case "Start Throw":
				spear.Release();
				break;
			case "N Throw Recover" or "Special End" or "Cancel All":
				spear.EndCast();
				break;
		}
	}

	private void BindProjectile(Fsm fsm) {
		GameObject? obj = fsm.Variables.FindFsmGameObject("Needle Damage")?.Value;
		if (projectile && projectile!.gameObject == obj) return;
		UnbindProjectile();
		if (!obj || !obj!.TryGetComponent(out DamageEnemies damage)) return;
		projectile = damage;
		projectile.DamagedEnemy += spear.HitTarget;
	}

	private void UnbindProjectile() {
		if (projectile) projectile!.DamagedEnemy -= spear.HitTarget;
		projectile = null;
	}

	internal void Thunk(HeroController hero, Fsm fsm) {
		if (spear.Contact.Observed && fsm == hero.silkSpecialFSM?.Fsm) spear.HitWall();
	}

	internal void Reset() {
		UnbindProjectile();
		special = null;
		cooldown = null;
	}
}
