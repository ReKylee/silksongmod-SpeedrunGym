using System;
using R3;
using HarmonyLib;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class ApexHook {
    private static Action<float>? peakReached;

    // Sampling Jump at the apex would miss a release followed by another press during the rise.
    internal static Observable<Apex> Observe(Observable<ButtonChange> releases) =>
        Observable.FromEvent<float>(handler => peakReached += handler, handler => peakReached -= handler)
            .WithLatestFrom(releases.Select(change => (ulong?)change.InputTick).Prepend((ulong?)null),
                (height, release) => new Apex(Time.timeAsDouble, height, release))
            .Share();

    [HarmonyPatch(typeof(HeroController), "FallCheck")]
    private static class Patches {
        // FallCheck already checks velocity. Read position only when falling begins.
        [HarmonyPrefix]
        private static void BeforeFall(HeroController __instance, out bool __state) =>
            __state = peakReached is not null && !__instance.cState.falling;

        [HarmonyPostfix]
        private static void AfterFall(HeroController __instance, bool __state, bool __runOriginal) {
            if (__state && __runOriginal && __instance.cState.falling)
                peakReached?.Invoke(((Component)__instance).transform.position.y);
        }
    }
}
