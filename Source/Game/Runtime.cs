using System;
using System.Diagnostics.CodeAnalysis;
using BepInEx.Logging;

namespace SpeedrunGym.Game;

internal static class Runtime {
    /// <summary>
    /// Checks whether <paramref name="hero"/> is active and free to practice.
    /// Room transitions have their own rules for keeping the input strip visible.
    /// </summary>
    internal static bool Playable([NotNullWhen(true)] HeroController? hero) =>
        hero && hero!.isActiveAndEnabled && hero.cState is {
            dead: false, hazardDeath: false, hazardRespawning: false, transitioning: false,
            isPaused: false, isInCutsceneMovement: false, recoiling: false, recoilFrozen: false
        };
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
