using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch]
internal static class PogoHitHook {
    // HeroDownAttack queues the bounce on the active attack only after checking the target.
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Targets() {
        yield return AccessTools.DeclaredMethod(typeof(Downspike), nameof(Downspike.QueueBounce));
        yield return AccessTools.DeclaredMethod(typeof(NailSlash), nameof(NailSlash.QueueBounce));
    }

    [HarmonyPostfix]
    private static void AfterContact(HeroController ___hc, bool __runOriginal) {
        if (__runOriginal && Moves.PogoHit.HasObservers)
            Moves.PogoHit.Raise(new PogoHit(Time.timeAsDouble, ___hc.cState.downspikeInvulnerabilitySteps > 0));
    }
}
