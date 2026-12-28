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

    internal static Observable<Vault> Vaulted() => SprintStates
        .Select(VaultOutcome).WhereNotNull().Share();

    private static Vault? VaultOutcome(FsmState state) {
        var previous = state.Fsm.PreviousActiveState?.Name;
        if (state.Name == "Vault!") return new Vault(Time.timeAsDouble, previous == "Dash To Vault");

        // A clamber region can also cancel the lift after the dash has ended.
        if (previous == "Dash To Vault" && state.Name == "No Sprint" && NoClamberRegion.IsClamberBlocked)
            return new Vault(Time.timeAsDouble, FromDash: true, ClamberBlocked: true);

        // Read the game's last bump test only when the dash ends without a vault.
        if (previous != "Dashed" || state.Name is not ("Try" or "No Sprint")) return null;
        var flags = state.Fsm.Variables;
        if (flags.FindFsmBool("Hit Wall")?.Value != true) return null;
        bool blocked = flags.FindFsmBool("Is Clamber Blocked")?.Value == true;
        bool conveyor = flags.FindFsmBool("On Conveyor")?.Value == true;
        return blocked || conveyor ? new Vault(Time.timeAsDouble, true, blocked, conveyor) : null;
    }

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
