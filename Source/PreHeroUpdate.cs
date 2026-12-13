using System;
using SpeedrunGym.Coaching;
using SpeedrunGym.Source.Moves;
using UnityEngine;

namespace SpeedrunGym.Source;

[DefaultExecutionOrder(HeroExecutionOrder - 1)]
internal class PreHeroUpdate : MonoBehaviour {
    private const int HeroExecutionOrder = 208;

    private void Update() {
        try {
            var hero = HeroController.UnsafeInstance;
            if (!SpeedrunGymPlugin.Instance || !SpeedrunGymPlugin.Instance.PrepareCoaching(hero)) return;

            TechniqueCoach.PreHeroUpdate(hero);
            JumpHeightGuide.PreHeroUpdate(hero);
            PogoEndlagDetector.PreHeroUpdate(hero);
            JumpTimingDetector.PreHeroUpdate(hero);
            WallJumpDetector.PreHeroUpdate(hero);
        } catch (Exception e) {
            Log.Error(e);
        }
    }
}
