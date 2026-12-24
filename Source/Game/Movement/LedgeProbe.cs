using UnityEngine;
using SpeedrunGym.Movement;

namespace SpeedrunGym.Game;

internal sealed class LedgeProbe {
    private const float LookAhead = 3;
    private const float Step = .05f;
    private const float Epsilon = .01f;
    private readonly RaycastHit2D[] hits = new RaycastHit2D[16];

    private readonly struct Approach(HeroController hero) {
        internal readonly Bounds Body = hero.Bounds;
        internal readonly Vector2 Forward = hero.cState.facingRight ? Vector2.right : Vector2.left;
        internal readonly float Travel = Mathf.Abs(hero.rb2d.linearVelocity.x * Time.deltaTime) + .13f;
        internal float RayY => Body.min.y + .2f;
        internal float X => Forward.x > 0 ? Body.max.x - .1f : Body.min.x + .1f;

        internal bool Cast(float y, float length, out RaycastHit2D hit) =>
            Helper.IsRayHittingNoTriggers(new Vector2(X, y), Forward, length, WallProbe.Layers, out hit);
    }

    internal readonly struct Lift(Vector2 face, float feetOffset, bool right) {
        internal Vector2 Face { get; } = face;
        internal float FeetOffset { get; } = feetOffset;
        internal bool Right { get; } = right;
    }

    internal static Lift? BeforeLift(HeroController hero) {
        var ray = new Approach(hero);
        return ray.Cast(ray.RayY, LookAhead, out var hit)
            ? new Lift(hit.point, hero.transform.position.y - ray.Body.min.y, hero.cState.facingRight)
            : null;
    }

    internal float? Clearance(HeroController hero, in Lift lift) =>
        hero.transform.position.y - lift.FeetOffset - Top(lift.Face, lift.Right);

    internal Obstacle? Profile(HeroController hero, bool hitWall) {
        var ray = new Approach(hero);
        RaycastHit2D? nearest = null;
        float length = ray.Travel + LookAhead;
        for (float y = ray.Body.min.y + Epsilon; y <= ray.Body.max.y - Epsilon; y += Step) {
            if (!ray.Cast(y, length, out var hit)) continue;
            if (nearest is not { } previous || hit.distance < previous.distance - Epsilon) nearest = hit;
        }
        if (nearest is not { } face) return null;
        if (Top(face.point, hero.cState.facingRight) is not { } top || top > ray.Body.max.y)
            return new Obstacle(Barrier.Wall);
        float pivot = hero.transform.position.y;
        if (top > pivot) return new Obstacle(Barrier.Low, top - pivot);
        if (hitWall) return null;
        if (top < ray.RayY) return new Obstacle(Barrier.High, ray.RayY - top);
        if (!ray.Cast(ray.RayY, length, out var foot) || foot.distance > face.distance + Epsilon) {
            float lip = face.point.y;
            for (float y = ray.RayY; y < lip; y += Step) {
                if (ray.Cast(y, length, out var test) && test.distance <= face.distance + Epsilon) {
                    lip = y;
                    break;
                }
            }
            return new Obstacle(Barrier.Overhang, lip - ray.RayY);
        }
        if (foot.distance <= ray.Travel + Epsilon) return new Obstacle(Barrier.Blocked);
        bool accelerating = Mathf.Abs(hero.rb2d.linearVelocity.x) < hero.DASH_SPEED - Epsilon;
        return new Obstacle(Barrier.Short, foot.distance - ray.Travel, accelerating);
    }

    private float? Top(Vector2 face, bool right) {
        Vector2 above = face + new Vector2(right ? Step : -Step, 2 * LookAhead);
        var filter = new ContactFilter2D { useLayerMask = true, layerMask = WallProbe.Layers, useTriggers = false };
        int count = Physics2D.Raycast(above, Vector2.down, filter, hits, 2 * LookAhead + Epsilon);
        if (count == hits.Length) return null;
        float? lowest = null;
        for (int i = 0; i < count; i++) {
            var hit = hits[i];
            if (hit.distance <= 0 || hit.normal.y <= .5f || hit.point.y < face.y - Epsilon) continue;
            if (!lowest.HasValue || hit.point.y < lowest) lowest = hit.point.y;
        }
        return lowest;
    }
}
