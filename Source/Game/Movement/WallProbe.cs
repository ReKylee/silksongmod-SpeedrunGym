using UnityEngine;
using SpeedrunGym.Movement;

namespace SpeedrunGym.Game;

internal static class WallProbe {
    internal const int Layers = 8448;
    private static Vector2 Facing(HeroController hero) => hero.cState.facingRight ? Vector2.right : Vector2.left;

    internal static bool Clinging(HeroController hero) {
        var s = hero.cState;
        return s.touchingWall && s.wallSliding && !s.onGround && !hero.wallLocked && !hero.queuedWallJumpInterrupt;
    }

    internal static WallBlock Check(HeroController hero, float direction) {
        var s = hero.cState;
        if (!hero.playerData.hasWalljump) return WallBlock.Locked;
        if (s.touchingNonSlider) return WallBlock.NonSlider;
        float reach = hero.WALLJUMP_BROLLY_RAY_LENGTH;
        if (!Helper.IsRayHittingNoTriggers(hero.transform.position, Facing(hero), reach, Layers, out var hit))
            return WallBlock.OutOfReach;
        if (NonSlider.TryGetNonSlider(hit.collider, out var surface) && surface.IsActive) return WallBlock.NonSlider;
        if (!hero.IsFacingNearWall(s.facingRight, reach, Color.green)) return WallBlock.TooShort;
        if (hero.dashingDown) return WallBlock.DownDash;
        if (!hero.wallLocked && hero.wallJumpChainStepsLeft <= 0 && Mathf.Abs(direction) <= Mathf.Epsilon)
            return WallBlock.NoDirection;
        return WallBlock.Clear;
    }

    internal static float? Gap(HeroController hero) {
        const float step = .05f;
        const int steps = 60;
        float reach = hero.WALLJUMP_BROLLY_RAY_LENGTH;
        if (!Helper.IsRayHittingNoTriggers(hero.transform.position, Facing(hero), reach + steps * step, Layers, out var hit)
            || NonSlider.TryGetNonSlider(hit.collider, out var surface) && surface.IsActive) return null;
        // The center ray gives a lower bound. The game's full height check still decides eligibility.
        int first = Mathf.Max(1, Mathf.FloorToInt((hit.distance - reach) / step));
        for (int i = first; i <= steps; i++) {
            float extra = i * step;
            if (hero.IsFacingNearWall(hero.cState.facingRight, reach + extra, Color.green)) return extra;
        }
        return null;
    }
}
