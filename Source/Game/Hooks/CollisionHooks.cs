using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpeedrunGym.Game;

[HarmonyPatch, HarmonyWrapSafe]
internal static class CollisionHooks {
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Targets() {
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.OnCollisionEnter2D));
        yield return AccessTools.Method(typeof(HeroController), nameof(HeroController.OnCollisionStay2D));
    }

    [HarmonyPostfix]
    private static void Collided(HeroController __instance, Collision2D collision) {
        if (Runtime.Game?.Height is { Measuring: true } height && Runtime.Observing(__instance)) height.Collision(__instance, collision);
    }
}
