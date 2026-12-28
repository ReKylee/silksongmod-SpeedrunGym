using R3;
using UnityEngine;

namespace SpeedrunGym.Game.Hooks;

internal static class StepHook {
    private const string Dip = "Jump Antic";

    internal static Observable<JumpDip> DipStarted() => HeroEvents.SprintStates
        .Where(state => state.Name == Dip)
        .Select(_ => new JumpDip(Time.timeAsDouble))
        .Share();

    // The sprint FSM can leave anticipation without proceeding to takeoff.
    internal static Observable<JumpDipEnd> DipEnded() => HeroEvents.SprintStates
        .Where(state => state.Fsm.PreviousActiveState?.Name == Dip)
        .Select(state => new JumpDipEnd(Time.timeAsDouble, state.Name == "Jump"))
        .Share();
}
