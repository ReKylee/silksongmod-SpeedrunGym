using UnityEngine;

namespace SpeedrunGym.Movement;

/// <summary>
/// Checks the floor under both feet at takeoff, downspike thrust and landing.
/// Moving platforms and sloped edges give unreliable height comparisons.
/// </summary>
internal sealed class JumpSurface {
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
        var bounds = hero.Bounds;
        if (bounds.size.y <= 0) return null;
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
