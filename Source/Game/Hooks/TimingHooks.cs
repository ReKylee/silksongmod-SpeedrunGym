using HarmonyLib;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game;

[HarmonyPatch(typeof(HeroController), nameof(HeroController.Update)), HarmonyWrapSafe]
internal static class TimingHooks {
    [HarmonyPrefix]
    private static void Before(HeroController __instance, out GameReader? __state) {
        __state = null;
        if (Runtime.Game is not { Running: true } game || __instance != HeroController.UnsafeInstance) return;
        var now = Runtime.Now;
        if (!game.BeginFrame(__instance, now)) return;
        __state = game;
        var session = game.Session;
        var state = __instance.cState;
        var jump = game.Inputs.Jump.At(now.Frame);
        if (jump.Edge != Edge.None && (game.Height.Measuring || game.Height.Visible))
            game.Height.BeforeHero(__instance, jump, session.Abilities);
        if (session.Edges.NearEdge || state.onGround && jump.Pressed && session.Edges.Observed)
            session.Edges.EdgeInput(now, jump.Edge, state.dashing || state.isSprinting, __instance.ledgeBufferSteps);
        if (session.Walls.Observed) game.Walls.BeforeHero(__instance, now, session.Abilities, jump);
        if (session.Sprints.PreparingDip || session.Presses.WaitingForRepress ||
            jump.Edge != Edge.None && (session.Presses.Observed || session.Walls.Observed)) {
            var press = session.Presses.Sample(now, jump.Edge, !state.onGround && !state.dashing,
                session.Sprints.MeasuringDip, session.Walls.TrackingCling);
            if (session.Sprints.PreparingDip)
                session.Sprints.DipInput(now, game.Inputs.Dash.At(now.Frame).Edge, press,
                    state.onGround && state.dashing && !state.airDashing);
        }
        if (session.Thrusts.Active) game.Thrusts.BeforeHero(__instance, now);
        session.Spear.BeforeUpdate(now);
    }

    [HarmonyPostfix]
    private static void After(HeroController __instance, GameReader? __state) {
        var game = __state;
        if (game == null) return;
        var session = game.Session;
        var state = __instance.cState;
        var now = Runtime.Now;
        if (session.Edges.NearEdge)
            session.Edges.SettleEdge(now, state.wallJumping || state.wallSliding || state.downSpikeBouncing,
                state.doubleJumping || state.floating, __instance.ledgeBufferSteps > 0,
                __instance.queuedWallJumpInterrupt || state.dashing || state.isSprinting);
        if (session.Thrusts.Active) session.Thrusts.SettleThrust(now, state.dashing || state.downSpikeBouncing);
        if (game.Height.Measuring || game.Height.Visible) game.Height.AfterHero(__instance, now, game.Inputs.Jump.Held);
        if (session.Walls.InputPending || session.Presses.Pending) game.Walls.AfterHero(__instance, now);
        if (session.Vaults.Observed) game.Vaults.Settle(__instance, now);
        game.Circlet.AfterHero(__instance, now);
    }
}
