using UnityEngine;
using SpeedrunGym.Movement;

namespace SpeedrunGym.Game;

// Only sample the terrain at launch, the start of thrust and the landing.
internal sealed class Terrain {
    private const float Tolerance = .04f;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[8];
    private readonly ContactFilter2D filter = new() {
        useTriggers = false,
        useLayerMask = true,
        layerMask = HeroController.GROUND_LAYERS,
    };

    internal readonly struct Floor(Transform surface, float y) {
        private readonly Quaternion rotation = surface.rotation;
        private readonly Vector3 position = surface.position;
        internal float Y { get; } = y;
        internal bool Stable => surface && surface.position == position && surface.rotation == rotation;
    }

    internal Floor? FlatFloor(HeroController hero, float reach = .5f) {
        if (!hero.col2d) return null;
        var bounds = hero.col2d.bounds;
        Vector2 center = new(bounds.center.x, bounds.min.y + .08f);
        var offset = Vector2.right * (.65f * bounds.extents.x);
        float depth = reach + .08f;
        if (Cast(center, depth) is not { } floor
            || Cast(center - offset, depth) is not { } left
            || Cast(center + offset, depth) is not { } right
            || Mathf.Abs(left.point.y - floor.point.y) > Tolerance
            || Mathf.Abs(right.point.y - floor.point.y) > Tolerance) return null;
        return new Floor(floor.collider.transform, floor.point.y);
    }

    internal bool SameFloor(HeroController hero, in Floor floor, float distance) =>
        floor.Stable && FlatFloor(hero, distance) is { } below && Mathf.Abs(below.Y - floor.Y) <= Tolerance;

    private RaycastHit2D? Cast(Vector2 origin, float depth) {
        int count = Physics2D.Raycast(origin, Vector2.down, filter, hits, depth);
        if (count == hits.Length) return null;
        RaycastHit2D nearest = default;
        for (int i = 0; i < count; i++) {
            var hit = hits[i];
            if (!hit.collider || hit.collider.isTrigger || nearest.collider && hit.distance >= nearest.distance) continue;
            nearest = hit;
        }
        if (!nearest.collider || nearest.normal.y < .995f) return null;
        var body = nearest.collider.attachedRigidbody;
        return !body || body.bodyType == RigidbodyType2D.Static ? nearest : null;
    }
}

internal readonly struct PhysicsContext(HeroController hero) {
    private readonly float speed = hero.JUMP_SPEED;
    private readonly int steps = hero.JUMP_STEPS;
    private readonly float gravity = hero.DEFAULT_GRAVITY;
    private readonly float hang = hero.AIR_HANG_GRAVITY;
    private readonly float world = Physics2D.gravity.y;
    private readonly float tick = Time.fixedDeltaTime;

    internal bool Matches(HeroController current) => speed == current.JUMP_SPEED && steps == current.JUMP_STEPS
        && gravity == current.DEFAULT_GRAVITY && hang == current.AIR_HANG_GRAVITY
        && world == Physics2D.gravity.y && tick == Time.fixedDeltaTime;

    internal static bool CanMeasure(HeroController hero, bool wall) {
        var s = hero.cState;
        return !s.swimming && !s.inUpdraft && !s.inWindRegion && !s.onConveyor && !s.onConveyorV
            && !s.wallSliding && !s.wallClinging && !s.isTouchingSlopeLeft && !s.isTouchingSlopeRight
            && !s.mantling && !s.isBinding && !s.bouncing && !s.shroomBouncing && !s.casting
            && !s.castRecoiling && !s.isToolThrowing && !s.superDashing && !s.evading
            && !s.whipLashing && !s.isFrosted && !s.dashing && !s.airDashing && !s.doubleJumping
            && !s.floating && !s.downSpikeBouncing && (wall ? !s.shuttleCock : !s.touchingWall && !s.wallJumping);
    }

    internal static ThrustProfile Thrust(HeroController hero) =>
        new(hero.Config.DownspikeSpeed, hero.Config.DownSpikeTime, Time.fixedDeltaTime);
}
