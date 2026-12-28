using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch]
internal static class PogoHitHook {
    internal static readonly Hook<PogoHit> Bounced = new();

    // HeroDownAttack queues the bounce on the active attack only after checking the target.
    [HarmonyTargetMethods]
    private static IEnumerable<MethodBase> Targets() {
        yield return AccessTools.DeclaredMethod(typeof(Downspike), nameof(Downspike.QueueBounce));
        yield return AccessTools.DeclaredMethod(typeof(NailSlash), nameof(NailSlash.QueueBounce));
    }

    [HarmonyPostfix]
    private static void AfterContact(HeroController ___hc, bool __runOriginal) {
        if (__runOriginal && Bounced.HasObservers)
            Bounced.Raise(new PogoHit(Time.timeAsDouble, ___hc.cState.downspikeInvulnerabilitySteps > 0));
    }
}

/// <summary>
/// Breakable scenery can register a downward hit without kicking Hornet back up.
/// Pods and balloons have separate callbacks for the strikes that actually bounce.
/// </summary>
[HarmonyPatch]
internal static class ObjectPogoHook {
    internal static readonly Hook<PogoHit> Hit = new();

    // HitResponded runs only after the target accepts the strike. A trigger overlap is insufficient.
    [HarmonyPostfix, HarmonyPatch(typeof(HeroDownAttack), "OnHitResponded")]
    private static void Scenery(in DamageEnemies.HitResponse __0, NailAttackBase ___attack, bool __runOriginal) {
        if (__runOriginal && ___attack.IsDamagerActive &&
            __0.Responder is IBreakerBreakable or BreakablePole or BreakablePoleSimple)
            Contact(__0.Hit);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(BouncePod), "DoBounce")]
    private static void Pod(in HitInstance ___lastHit, bool __runOriginal) {
        if (__runOriginal) Contact(___lastHit);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(BounceBalloon), "Bounce")]
    private static void Balloon(in HitInstance __0, bool __runOriginal) {
        if (__runOriginal) Contact(__0);
    }

    private static void Contact(in HitInstance hit) {
        if (!Hit.HasObservers || hit.IsHarpoon || hit.AttackType != AttackTypes.Nail) return;
        Hit.Raise(new PogoHit(Time.timeAsDouble, Protected: false));
    }
}
