namespace SpeedrunGym.Game.Hooks;

internal static class GameHooks {
    /// <summary>
    /// A pause or a same-room restore can keep the same hero and devices alive.
    /// Forget pending inputs and contacts before accepting another action.
    /// </summary>
    internal static void ResetInputs() {
        InputTiming.ResetActive();
        InputEvents.Reset();
        WallJumpHook.Reset();
        JumpHook.Reset();
        LandingHook.Reset();
        SpearHook.CancelSelection();
        CircletHook.Reset();
    }
}
