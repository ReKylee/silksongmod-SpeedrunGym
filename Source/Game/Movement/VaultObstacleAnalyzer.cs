using SpeedrunGym.Gameplay.Movement;
using UnityEngine;

namespace SpeedrunGym.Game.Movement;

internal sealed class VaultObstacleAnalyzer {
	private const float LookAhead = 3;
	private const float Step = .05f;
	private const float Epsilon = .01f;
	private const int Layers = 8448;
	private readonly RaycastHit2D[] hits = new RaycastHit2D[16];

	internal VaultObstacle? Profile(HeroController hero, bool hitWall, out float? topY) {
		topY = null;
		Approach ray = new(hero);
		RaycastHit2D? nearest = null;
		float length = ray.Travel + LookAhead;
		for (float y = ray.Body.min.y + Epsilon; y <= ray.Body.max.y - Epsilon; y += Step) {
			if (!ray.Cast(y, length, out RaycastHit2D hit)) continue;
			if (nearest is not { } previous || hit.distance < previous.distance - Epsilon) nearest = hit;
		}

		if (nearest is not { } face) return null;
		topY = Top(face.point, hero.cState.facingRight);
		if (topY is not { } top || top > ray.Body.max.y) return new VaultObstacle(Barrier.Wall);
		float pivot = hero.transform.position.y;
		if (top > pivot) return new VaultObstacle(Barrier.Low, top - pivot);
		if (hitWall) return null;
		if (top < ray.RayY) return new VaultObstacle(Barrier.High, ray.RayY - top);
		if (!ray.Cast(ray.RayY, length, out RaycastHit2D foot) || foot.distance > face.distance + Epsilon) {
			float lip = face.point.y;
			for (float y = ray.RayY; y < lip; y += Step)
				if (ray.Cast(y, length, out RaycastHit2D test) && test.distance <= face.distance + Epsilon) {
					lip = y;
					break;
				}

			return new VaultObstacle(Barrier.Overhang, lip - ray.RayY);
		}

		if (foot.distance <= ray.Travel + Epsilon) return new VaultObstacle(Barrier.Blocked);
		bool accelerating = Mathf.Abs(hero.rb2d.linearVelocity.x) < hero.DASH_SPEED - Epsilon;
		return new VaultObstacle(Barrier.Short, foot.distance - ray.Travel, accelerating);
	}

	private float? Top(Vector2 face, bool right) {
		Vector2 above = face + new Vector2(right ? Step : -Step, 2 * LookAhead);
		ContactFilter2D filter = new() { useLayerMask = true, layerMask = Layers, useTriggers = false };
		int count = Physics2D.Raycast(above, Vector2.down, filter, hits, 2 * LookAhead + Epsilon);
		if (count == hits.Length) return null;
		float? lowest = null;
		for (int i = 0; i < count; i++) {
			RaycastHit2D hit = hits[i];
			if (hit.distance <= 0 || hit.normal.y <= .5f || hit.point.y < face.y - Epsilon) continue;
			if (!lowest.HasValue || hit.point.y < lowest) lowest = hit.point.y;
		}

		return lowest;
	}

	private readonly struct Approach(HeroController hero) {
		internal readonly Bounds Body = hero.Bounds;
		internal readonly Vector2 Forward = hero.cState.facingRight ? Vector2.right : Vector2.left;
		internal readonly float Travel = Mathf.Abs(hero.rb2d.linearVelocity.x * Time.deltaTime) + .13f;
		internal float RayY => Body.min.y + .2f;
		internal float X => Forward.x > 0 ? Body.max.x - .1f : Body.min.x + .1f;

		internal bool Cast(float y, float length, out RaycastHit2D hit) =>
			Helper.IsRayHittingNoTriggers(new Vector2(X, y), Forward, length, Layers, out hit);
	}
}
