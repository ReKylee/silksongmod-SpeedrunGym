using HarmonyLib;
using R3;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

[HarmonyPatch]
internal static class HeightHooks {
    private static readonly Subject<HeroController> thrusts = new();
    private static readonly Subject<Collision2D> contacts = new();

    /// <summary>
    /// The downspike starts moving here. The earlier slash tells us when Hornet winds up.
    /// </summary>
    internal static Observable<HeroController> ThrustStarted => thrusts;
    internal static Observable<Collision2D> Collided => contacts;

    // HazardRespawnReset grounds Hornet directly, bypassing the normal landing callback.
    internal static Observable<Unit> HazardDeath { get; } = HeroEvents.ForHero(hero =>
        Observable.FromEvent(
            handler => hero.OnHazardDeath += handler,
            handler => hero.OnHazardDeath -= handler));

    [HarmonyPostfix, HarmonyPatch(typeof(Downspike), nameof(Downspike.StartSlash))]
    private static void AfterThrust(HeroController ___hc, bool __runOriginal) {
        if (__runOriginal && ___hc.cState.downSpiking)
            thrusts.OnNext(___hc);
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), "OnCollisionEnter2D")]
    private static void AfterCollision(Collision2D collision, bool __runOriginal) {
        if (__runOriginal) contacts.OnNext(collision);
    }
}
