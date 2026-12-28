using System;
using System.Diagnostics.CodeAnalysis;
using BepInEx.Logging;

namespace SpeedrunGym.Game;

internal static class Runtime {
    /// <summary>
    /// Hit-stop and hazard recovery interrupt movement, but the player is still in the room.
    /// Only techniques that span a doorway keep their pin through a room transition.
    /// </summary>
    internal static bool ShowHud([NotNullWhen(true)] HeroController? hero, bool crossesRooms = false) {
        if (!hero || hero!.cState is not { dead: false, isPaused: false } state) return false;
        if (state.hazardDeath || state.hazardRespawning) return true;
        return hero.isActiveAndEnabled && (state.transitioning ? crossesRooms : !state.isInCutsceneMovement);
    }
}

internal static class Log {
    internal static ManualLogSource? Source { get; set; }

    internal static void Warning(string message) => Source?.LogWarning(message);
    internal static void Error(Exception error) => Error("Practice callback failed", error);

    internal static void Completed(R3.Result completion) {
        if (completion.Exception is { } error) Error(error);
    }

    internal static void Error(string message, Exception error) {
        if (Source is not { } logger) return;
        // Formatting a stack trace through a patched method can throw a second exception.
        string detail;
        try { detail = error.ToString(); }
        catch (Exception) { detail = error.Message; }
        logger.LogError($"{message}\n{detail}");
    }
}
