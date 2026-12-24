using HarmonyLib;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay.Movement;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.Update))]
[HarmonyWrapSafe]
internal static class TimingHooks {
	[HarmonyPrefix]
	private static void Before(HeroController __instance, out GameReader? __state) {
		__state = null;
		if (Runtime.Game is not { Running: true } game || __instance != HeroController.UnsafeInstance) return;
		Tick now = Runtime.Now;
		if (!game.BeginFrame(__instance, now)) return;
		__state = game;
		PracticeSession session = game.Session;
		HeroControllerStates state = __instance.cState;
		ControlState jump = game.Inputs.Jump.At(now.Frame);
		if (jump.Edge != Edge.None && game.Height.NeedsUpdate)
			game.Height.BeforeHero(__instance, jump, session.Abilities);
		if (session.Edges.NearEdge || (state.onGround && jump.Pressed && session.Edges.Observed))
			session.Edges.EdgeInput(now, jump.Edge, state.dashing || state.isSprinting, __instance.ledgeBufferSteps);
		if (session.Walls.Observed) game.Walls.BeforeHero(__instance, now, session.Abilities, jump);
		if (session.Sprints.PreparingDip || session.Presses.WaitingForRepress ||
			(jump.Edge != Edge.None && (session.Presses.Observed || session.Walls.Observed))) {
			JumpPress press = session.Presses.Sample(now, jump.Edge, state is { onGround: false, dashing: false },
													 session.Sprints.MeasuringDip, session.Walls.TrackingCling);
			if (session.Sprints.PreparingDip)
				session.Sprints.DipInput(now, game.Inputs.Dash.At(now.Frame).Edge, press,
										 state is { onGround: true, dashing: true, airDashing: false });
		}

		if (session.Thrusts.Active) game.Thrusts.BeforeHero(__instance, now);
		session.Spear.BeforeUpdate(now);
	}

	[HarmonyPostfix]
	private static void After(HeroController __instance, GameReader? __state) {
		GameReader? game = __state;
		if (game == null) return;
		PracticeSession session = game.Session;
		HeroControllerStates state = __instance.cState;
		Tick now = Runtime.Now;
		if (session.Edges.NearEdge)
			session.Edges.SettleEdge(now, state.wallJumping || state.wallSliding || state.downSpikeBouncing,
									 state.doubleJumping || state.floating, __instance.ledgeBufferSteps > 0,
									 __instance.queuedWallJumpInterrupt || state.dashing || state.isSprinting);
		if (session.Thrusts.Active) session.Thrusts.SettleThrust(now, state.dashing || state.downSpikeBouncing);
		if (game.Height.NeedsUpdate) game.Height.AfterHero(__instance, now, game.Inputs.Jump.Held);
		if (session.Walls.InputPending || session.Presses.Pending) game.Walls.AfterHero(__instance, now);
		if (session.Vaults.Observed) game.Vaults.Settle(__instance, now);
		game.Circlet.AfterHero(__instance, now);
	}
}
