using System;
using System.Diagnostics.CodeAnalysis;
using SpeedrunGym.Attempts;
using UnityEngine;

namespace SpeedrunGym.Game;

// The Harmony entry points are static. Instance state lives only as long as the plugin.
internal static class Runtime {
    internal static SpeedrunGymPlusPlugin? Plugin { get; set; }
    internal static GameReader? Game => Plugin?.Game;

    internal static void InputChanged(InControl.PlayerAction action) => Game?.Inputs.Changed(action);

    // Unity keeps counting rendered frames while the game clock is stopped.
    internal static int Frame => Time.frameCount - (Plugin?.PausedFrames ?? 0);
    internal static Tick Now => new(Frame, Time.timeAsDouble);

    internal static bool Playable([NotNullWhen(true)] HeroController? hero) =>
        hero && hero!.isActiveAndEnabled && hero.cState is {
            dead: false, hazardDeath: false, hazardRespawning: false, transitioning: false,
            isPaused: false, isInCutsceneMovement: false, recoiling: false, recoilFrozen: false
        };

    internal static bool Observing([NotNullWhen(true)] HeroController? hero) =>
        Plugin is { Paused: false, Game.Running: true } && Time.timeScale > 0 &&
        hero == HeroController.UnsafeInstance && Playable(hero);
}

internal static class Log {
    internal static void Warning(string text) => Runtime.Plugin?.Output.LogWarning(text);
    internal static void Error(Exception error) => Error("Practice callback failed", error);

    internal static void Error(string message, Exception error) {
        // Formatting a patched stack trace can itself throw.
        string detail;
        try { detail = error.ToString(); }
        catch (Exception) { detail = error.Message; }
        Runtime.Plugin?.Output.LogError($"{message}: {detail}");
    }
}
