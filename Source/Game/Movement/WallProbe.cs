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

    // Only run the longer probe after a missed press. The near-wall check includes wall height.
    internal static float? Gap(HeroController hero) {
        float reach = hero.WALLJUMP_BROLLY_RAY_LENGTH;
        if (!Helper.IsRayHittingNoTriggers(hero.transform.position, Facing(hero), reach + 3, Layers, out var hit)
            || NonSlider.TryGetNonSlider(hit.collider, out var surface) && surface.IsActive) return null;
        for (int step = 1; step <= 60; step++) {
            float extra = step * .05f;
            if (hero.IsFacingNearWall(hero.cState.facingRight, reach + extra, Color.green)) return extra;
        }
        return null;
    }
}
