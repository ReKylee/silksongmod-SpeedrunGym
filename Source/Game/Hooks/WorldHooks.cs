using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker;
using SpeedrunGym.Game.Skills;
using SpeedrunGym.Gameplay.Movement;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch]
[HarmonyWrapSafe]
internal static class WorldHooks {
	[HarmonyPrefix]
	[HarmonyPatch(typeof(GameManager), nameof(GameManager.BeginSceneTransition))]
	private static void Leaving(GameManager __instance) {
		if (__instance == GameManager.UnsafeInstance) Runtime.Context?.LeaveScene();
	}

	[HarmonyPrefix]
	[HarmonyPatch(typeof(GameManager), nameof(GameManager.FinishedEnteringScene))]
	private static void Entering(GameManager __instance) {
		if (__instance != GameManager.UnsafeInstance || __instance.GameState != GameState.ENTERING_LEVEL) return;
		Runtime.Context?.ApplyAbilities();
		HeroController? hero = __instance.hero_ctrl;
		if (!hero || hero != HeroController.UnsafeInstance || !hero.sceneEntryGate) return;
		if (hero.gatePosition is GatePosition.left or GatePosition.right
			&& hero.sceneEntryGate.name == __instance.entryGateName &&
			hero is { exitedSuperDashing: false, exitedQuake: false })
			Runtime.Game?.Enter(hero);
	}

	[HarmonyPrefix]
	[HarmonyPatch(typeof(Fsm), nameof(Fsm.EnterState), typeof(FsmState))]
	private static void EnteringState(Fsm __instance, FsmState? state) {
		if (state == null) return;
		if (state.Name == "Flap Move") Runtime.Context?.Tools.Craw.OnFlap(__instance, state);
		if (Runtime.Game is not { Running: true } game) return;
		HeroController? hero = HeroController.UnsafeInstance;
		if (!hero) return;
		string name = state.Name;
		if (__instance == hero.sprintFSM?.Fsm) {
			if (!Runtime.Observing(hero)) return;
			SprintJumps sprint = game.Session.Sprints;
			if (sprint.PreparingDip) {
				if (name == "Jump Antic") sprint.DipStart(Runtime.Now);
				else sprint.DipExit(name == "Jump");
			}

			if (game.Session.Vaults.Observed) game.Vaults.SprintState(hero, name, Runtime.Now);
			if (name == "Start Attack") game.Inputs.SprintAttack.Emit(Runtime.Now);
		}
		else if (__instance == hero.harpoonDashFSM?.Fsm) {
			if (Runtime.Observing(hero)) game.Contacts.ClawlineState(name, Runtime.Now);
		}
		else if (__instance == hero.toolsFSM?.Fsm) {
			if (!Runtime.Observing(hero) || hero.cState.onGround) return;
			if (name == "Flea Brew Start") game.Session.Brewing.Emit(Runtime.Now);
			else if (name == "Flea Brew Burst") game.Session.Drank.Emit(Runtime.Now);
		}
		else if (__instance == hero.silkSpecialFSM?.Fsm) {
			if (Runtime.Observing(hero)) game.Spear.OnState(hero, __instance, name, Runtime.Now);
		}
		else if (__instance.Name == CircletReader.Cooldown && Runtime.Observing(hero)) {
			game.Circlet.OnState(hero, __instance, name, Runtime.Now);
		}
	}

	[HarmonyPrefix]
	[HarmonyPatch(typeof(InputHandler), nameof(InputHandler.Update))]
	private static bool ReadMenu(InputHandler __instance) =>
		__instance != InputHandler.UnsafeInstance || Runtime.Context?.ProcessMenu() != true;
}
