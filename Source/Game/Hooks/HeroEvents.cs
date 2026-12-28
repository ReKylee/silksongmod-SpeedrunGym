using System;
using R3;
using HutongGames.PlayMaker;
using InControl;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

/// <summary>
/// Native callbacks belong to a particular hero. Switch subscriptions when the game replaces her.
/// </summary>
internal static class HeroEvents {
    private static readonly Observable<HeroController> heroChanged =
        Observable.FromEvent<HeroController.HeroSetDelegate, HeroController>(
            notify => notify.Invoke,
            handler => HeroController.OnHeroInstanceSet += handler,
            handler => HeroController.OnHeroInstanceSet -= handler)
        .Share();

    internal static Observable<DoubleJump> DoubleJumped() => ForHero(hero =>
        Observable.FromEvent(
            handler => hero.OnDoubleJumped += handler,
            handler => hero.OnDoubleJumped -= handler)
        .Select(_ => new DoubleJump(Time.timeAsDouble, InputManager.CurrentTick)));

    internal static Observable<FsmState> SprintStates { get; } =
        ForHero(hero => States(hero, h => h.sprintFSM));

    internal static Observable<T> ForHero<T>(Func<HeroController, Observable<T>> observe) =>
        Observable.Defer(() => HeroController.UnsafeInstance is { } hero ? heroChanged.Prepend(hero) : heroChanged)
            .Select(observe)
            .Switch()
            .Share();

    // PlayMaker can replace the serialized FSM with its template after HeroController.Awake.
    internal static Observable<FsmState> States(HeroController hero, Func<HeroController, PlayMakerFSM?> select) =>
        Observable.FromEvent<HeroController.HeroInPosition, bool>(
                notify => notify.Invoke,
                handler => hero.heroInPosition += handler,
                handler => hero.heroInPosition -= handler)
            .Select(_ => select(hero)?.Fsm)
            .Prepend(select(hero)?.Fsm)
            .DistinctUntilChanged()
            .Select(fsm => fsm is null ? Observable.Empty<FsmState>() : Observable.FromEvent<FsmState>(
                handler => fsm.StateChanged += handler,
                handler => fsm.StateChanged -= handler))
            .Switch();
}
