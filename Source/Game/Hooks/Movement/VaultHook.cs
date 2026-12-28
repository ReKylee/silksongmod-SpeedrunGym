using HutongGames.PlayMaker;
using R3;
using UnityEngine;
using Translate = HutongGames.PlayMaker.Actions.Translate;

namespace SpeedrunGym.Game.Hooks;

internal static class VaultHook {
    private readonly record struct Ledge(float X, bool FacingRight, float? Clearance = null) {
        internal bool Crossed(Bounds body) => FacingRight ? body.max.x > X : body.min.x < X;
    }

    internal static Observable<Vault> DashVaults() => Observable.Defer(() => {
        Fsm? lifting = null;
        Ledge? ledge = null;
        return HeroEvents.SprintStates.Select(Observe).WhereNotNull();

        Vault? Observe(FsmState state) {
            var previous = state.Fsm.PreviousActiveState?.Name;
            if (previous == null) return null;
            bool lifted = lifting == state.Fsm && previous == "Vault!";
            lifting = null;
            if (previous is not ("Dashed" or "Dash To Vault") && !lifted) return null;

            // Both paths play "Mantle Vault". A full mantle takes control and sets
            // mantling before it sends SPRINT CANCEL. Only a completed lift reaches Land.
            var hero = HeroController.UnsafeInstance;
            if (!hero) return null;
            if (hero.cState.mantling) return new Vault(Time.timeAsDouble, VaultExit.Mantled);
            if (lifted) {
                if (state.Name != "Land") return null;
                // Land marks the end of the animation. Hornet can still be against the wall.
                var exit = ledge switch {
                    { } lip when !lip.Crossed(hero.Bounds) => VaultExit.Stalled,
                    { Clearance: { } } => VaultExit.Landed,
                    _ => VaultExit.Unmeasured
                };
                return new Vault(Time.timeAsDouble, exit, ledge?.Clearance);
            }

            if (previous == "Dashed") return Blocker(state);
            if (state.Name == "No Sprint" && NoClamberRegion.IsClamberBlocked)
                return new Vault(Time.timeAsDouble, VaultExit.ClamberBlocked);
            if (state.Name != "Vault!") return null;
            lifting = state.Fsm;
            ledge = FindLedge(hero, state);
            return null;
        }
    }).Share();

    private static Vault? Blocker(FsmState state) {
        if (state.Name is not ("Try" or "No Sprint")) return null;
        var flags = state.Fsm.Variables;
        if (flags.FindFsmBool("Hit Wall")?.Value != true) return null;
        if (flags.FindFsmBool("Is Clamber Blocked")?.Value == true)
            return new Vault(Time.timeAsDouble, VaultExit.ClamberBlocked);
        return flags.FindFsmBool("On Conveyor")?.Value == true ? new Vault(Time.timeAsDouble, VaultExit.Conveyor) : null;
    }

    // StateChanged precedes the lift. Read its configured translation before physics can
    // push the feet up and turn a negative clearance into a positive one.
    private static Ledge? FindLedge(HeroController hero, FsmState state) {
        var body = hero.Bounds;
        var forward = hero.cState.facingRight ? Vector2.right : Vector2.left;
        // Probe at the height used by CharacterBumpCheck.CheckForBump.
        var foot = new Vector2(body.center.x, body.min.y + .2f);
        float reach = body.extents.x + hero.DASH_SPEED * Time.deltaTime + .03f;
        if (!Helper.IsRayHittingNoTriggers(foot, forward, reach, HeroController.GROUND_LAYERS, out var face))
            return null;
        var ledge = new Ledge(face.point.x, hero.cState.facingRight);
        var above = new Vector2(face.point.x + forward.x * .05f, body.max.y);
        if (!Helper.IsRayHittingNoTriggers(above, Vector2.down, body.size.y, HeroController.GROUND_LAYERS, out var top)
            || top.distance <= 0 || top.normal.y <= .5f || top.collider != face.collider) return ledge;

        foreach (var action in state.Actions)
            if (action is Translate { Enabled: true } lift)
                return ledge with { Clearance = body.min.y + lift.y.Value - top.point.y };
        return ledge;
    }
}
