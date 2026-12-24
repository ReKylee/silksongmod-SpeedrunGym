using HutongGames.PlayMaker;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game;

internal sealed class VaultReader(PracticeSession session) {
    private readonly MantleSkip mantle = new(session);
    private readonly LedgeProbe ledges = new();
    private bool lifting;
    private (bool Hit, Obstacle? Face)? pending;
    private LedgeProbe.Lift? lift;

    internal bool Dashing { get; private set; }

    internal void Enter(HeroController hero, string state) {
        if (state == "Dashed") {
            Reset();
            Dashing = true;
            mantle.Begin();
            return;
        }
        if (!Dashing) return;
        Dashing = false;
        pending = null;
        if (state == "Dash To Vault") {
            lifting = true;
            lift = LedgeProbe.BeforeLift(hero);
        }
        else mantle.End(hero.mantleFSM.ActiveStateName != "Idle");
    }

    internal void Bump(HeroController hero, bool hit) {
        if (Dashing) pending = (hit, ledges.Profile(hero, hit));
    }

    // The bump action runs before the FSM has resolved clamber blockers and applied the lift.
    internal void Settle(HeroController hero) {
        if (!lifting && !pending.HasValue) return;
        if (!hero.sprintFSM) {
            Reset();
            return;
        }
        if (lifting) {
            float? margin = hero.sprintFSM.ActiveStateName == "Vault!" && lift is { } before
                ? ledges.Clearance(hero, before) : null;
            mantle.Lift(margin);
            Reset();
        }
        else if (pending is { } check && hero.sprintFSM.ActiveStateName == "Dashed") {
            pending = null;
            var vars = hero.sprintFSM.FsmVariables;
            mantle.Check(check.Face, check.Hit, check.Hit && Flag(vars, "Is Clamber Blocked"),
                check.Hit && Flag(vars, "On Conveyor"), check.Hit && Flag(vars, "High Wall"));
        }
    }

    private static bool Flag(FsmVariables vars, string key) => vars.FindFsmBool(key).Value;

    internal void Reset() {
        if (Dashing || lifting) mantle.Reset();
        Dashing = lifting = false;
        pending = null;
        lift = null;
    }
}
