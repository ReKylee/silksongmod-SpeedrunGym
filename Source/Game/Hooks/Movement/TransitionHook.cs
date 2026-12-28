using R3;
using GlobalEnums;
using HarmonyLib;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class TransitionHook {
    private static readonly Subject<GameManager> entries = new();
    private static readonly Subject<HeroController> inputAccepted = new();

    private static readonly Observable<SceneLoad> leaving =
        Observable.FromEvent<GameManager.SceneTransitionBeganDelegate, SceneLoad>(
            notify => notify.Invoke,
            handler => GameManager.SceneTransitionBegan += handler,
            handler => GameManager.SceneTransitionBegan -= handler)
        .Share();

    // TransitionPoint sets the leave direction for gate crossings. Loading a save also raises this event.
    internal static Observable<RoomExit> RoomExited() => leaving
        .Where(load => load.SceneLoadInfo is {
            IsFirstLevelForPlayer: false,
            HeroLeaveDirection: not null and not GatePosition.unknown
        })
        .Select(_ => new RoomExit(Time.timeAsDouble))
        .Share();

    internal static Observable<RoomEntry> RoomEntered() => entries.Select(game => {
        var hero = game.hero_ctrl;
        if (game.GameState != GameState.ENTERING_LEVEL || !hero || !hero.sceneEntryGate
            || hero.gatePosition is not (GatePosition.left or GatePosition.right)
            || hero.sceneEntryGate.name != game.entryGateName || !hero.playerData.hasDash
            || hero.exitedSuperDashing || hero.exitedQuake)
            return Observable.Empty<RoomEntry>();

        var enteredAt = Time.timeAsDouble;
        if (hero.acceptingInput) return Observable.Return(new RoomEntry(enteredAt, enteredAt));

        // Sprinting can defer control until after the room loads. A new entry replaces this wait.
        return inputAccepted.Where(controller => controller == hero).Take(1).TakeUntil(leaving)
            .Select(_ => new RoomEntry(Time.timeAsDouble, enteredAt));
    }).Switch().Share();

    [HarmonyPatch]
    private static class Patches {
        // The native OnFinishedEnteringScene event runs after ENTERING_LEVEL has been cleared.
        [HarmonyPrefix, HarmonyPatch(typeof(GameManager), nameof(GameManager.FinishedEnteringScene))]
        private static void BeforeEntry(GameManager __instance) => entries.OnNext(__instance);

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.AcceptInput))]
        private static void AfterInputAccepted(HeroController __instance, bool __runOriginal) {
            if (__runOriginal && __instance.acceptingInput)
                inputAccepted.OnNext(__instance);
        }
    }
}
