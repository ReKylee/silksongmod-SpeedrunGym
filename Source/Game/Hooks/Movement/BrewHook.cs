using R3;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class BrewHook {
    private const string BurstState = "Flea Brew Burst";

    internal static readonly Observable<GameEvent?> Events = HeroEvents.ForHero(hero =>
        HeroEvents.States(hero, h => h.toolsFSM)
            .Select(state => state.Name switch {
                "Flea Brew Start" => (GameEvent)new Brew(Time.timeAsDouble, InputManager.CurrentTick),
                BurstState => new BrewBurst(Time.timeAsDouble),
                _ when state.Fsm.PreviousActiveState?.Name == BurstState => new BrewEnd(Time.timeAsDouble),
                _ => null
            }));
}
