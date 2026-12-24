using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using HutongGames.PlayMaker;

namespace SpeedrunGym.Game;

internal sealed class VaultReader(DashVaults vaults) {
    private readonly VaultObstacleAnalyzer obstacleAnalyzer = new();
    private bool dashing, lifting;
    private (bool Hit, bool High, VaultObstacle? Face)? pending;
    private VaultObstacle? obstacle;
    private float feetBelowPivot;
    private float? probedTop;

    internal void SprintState(HeroController hero, string state, Tick now) {
        if (state == "Dashed") {
            Reset();
            dashing = true;
            vaults.BeginVault(now);
        }
        else if (dashing) {
            dashing = false;
            pending = null;
            if (state == "Dash To Vault") {
                lifting = true;
                feetBelowPivot = hero.transform.position.y - hero.Bounds.min.y;
            }
            else {
                vaults.EndVault(now, false, null, obstacle);
                Reset();
            }
        }
    }

    internal void Bump(HeroController hero, bool bump, bool hit, bool high) {
        if (!dashing || !bump && !hit && !high) return;
        var face = obstacleAnalyzer.Profile(hero, hit, out var topY);
        if (topY.HasValue) probedTop = topY;
        pending = (hit, high, face);
    }

    internal void Settle(HeroController hero, Tick now) {
        if (!lifting && !pending.HasValue) return;
        if (!hero.sprintFSM) {
            Reset();
            return;
        }
        if (lifting) {
            float? margin = hero.sprintFSM.ActiveStateName == "Vault!" && probedTop is { } top
                ? hero.transform.position.y - feetBelowPivot - top : null;
            Reset();
            vaults.EndVault(now, true, margin, null);
        }
        else if (pending is { } check && hero.sprintFSM.ActiveStateName == "Dashed") {
            pending = null;
            obstacle = Blocker(hero.sprintFSM.FsmVariables, check);
        }
    }

    private static VaultObstacle? Blocker(FsmVariables variables,
        (bool Hit, bool High, VaultObstacle? Face) check) =>
        !check.Hit ? check.Face
        : Flag(variables, "Is Clamber Blocked") ? new(Barrier.Clamber)
        : Flag(variables, "On Conveyor") ? new(Barrier.Conveyor)
        : (check.High || Flag(variables, "High Wall")) ? check.Face ?? new(Barrier.Body)
        : null;

    private static bool Flag(FsmVariables variables, string key) => variables.FindFsmBool(key)?.Value == true;

    internal void Reset() {
        dashing = lifting = false;
        pending = null;
        obstacle = null;
        feetBelowPivot = 0;
        probedTop = null;
        vaults.Reset();
    }
}
