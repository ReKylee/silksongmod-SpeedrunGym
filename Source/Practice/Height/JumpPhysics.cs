using UnityEngine;

namespace SpeedrunGym.Movement;

/// <summary>
/// Jump measurements remain comparable only while the crest and the world's physics agree.
/// </summary>
internal readonly record struct JumpPhysics(float Speed, int Steps, float Gravity, float Hang, float WorldGravity, float Tick) {
    internal static JumpPhysics Read(HeroController hero) =>
        new(hero.JUMP_SPEED, hero.JUMP_STEPS, hero.DEFAULT_GRAVITY, hero.AIR_HANG_GRAVITY,
            Physics2D.gravity.y, Time.fixedDeltaTime);

    internal static bool CanMeasure(HeroController hero, bool wall) {
        var s = hero.cState;
        return !s.swimming && !s.inUpdraft && !s.inWindRegion && !s.onConveyor && !s.onConveyorV
            && !s.wallSliding && !s.wallClinging && !s.isTouchingSlopeLeft && !s.isTouchingSlopeRight
            && !s.mantling && !s.isBinding && !s.bouncing && !s.shroomBouncing && !s.casting
            && !s.castRecoiling && !s.isToolThrowing && !s.superDashing && !s.evading
            && !s.whipLashing && !s.isFrosted && !s.dashing && !s.airDashing && !s.doubleJumping
            && !s.floating && !s.downSpikeBouncing && (wall ? !s.shuttleCock : !s.touchingWall && !s.wallJumping);
    }
}

internal readonly record struct DownspikeProfile(HeroControllerConfig Crest, float Speed, float Duration, float Tick) {
    internal static DownspikeProfile? Read(HeroController hero) {
        var config = hero.Config;
        if (hero.cState.shuttleCock || !config.DownspikeThrusts ||
            config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike) return null;
        return new(config, config.DownspikeSpeed, config.DownSpikeTime, Time.fixedDeltaTime);
    }

    /// <summary>
    /// Distance covered by one full thrust. The game applies a tick at time zero and again
    /// when the timer equals the configured duration, so use the same float accumulation.
    /// </summary>
    internal HeightReference? Target(float marginMs) {
        if (!(Duration > 0 && Tick > 0 && Duration / Tick <= 4096 && Speed > 0) ||
            !float.IsFinite(Tick) || !float.IsFinite(Speed)) return null;
        float elapsed = 0;
        do elapsed += Tick;
        while (elapsed <= Duration);
        return new HeightReference(Speed * elapsed, Speed * marginMs * .001f);
    }
}
