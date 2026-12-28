using System;
using System.Reflection;
using BepInEx.Bootstrap;
using R3;

namespace SpeedrunGym.Game;

internal static class SaveStates {
    /// <summary>
    /// Calls <paramref name="reset"/> before DebugMod loads a savestate. Restoring within the
    /// current room skips Unity's scene change callbacks.
    /// </summary>
    /// <returns>
    /// A subscription to dispose when the plugin stops, or <see langword="null"/> if DebugMod
    /// is absent or does not expose a compatible load event.
    /// </returns>
    internal static IDisposable? Listen(Action reset) {
        if (!Chainloader.PluginInfos.TryGetValue("io.github.hk-speedrunning.debugmod", out var mod) || !mod.Instance)
            return null;

        try {
            var state = mod.Instance.GetType().Assembly.GetType("DebugMod.SaveStates.SaveState");
            var beforeLoad = state?.GetEvent("BeforeLoad", BindingFlags.Public | BindingFlags.Static);
            if (beforeLoad?.EventHandlerType is not { } signature) {
                Log.Warning("DebugMod does not expose the BeforeLoad savestate event.");
                return null;
            }

            // Accept the save object without taking a compile-time dependency on DebugMod.
            Action<object> restore = _ => {
                try { reset(); }
                catch (Exception error) { Log.Error("Could not reset practice before loading a savestate", error); }
            };
            var handler = restore.Method.CreateDelegate(signature, restore.Target);
            beforeLoad.AddEventHandler(null, handler);
            return Disposable.Create(() => beforeLoad.RemoveEventHandler(null, handler));
        }
        catch (Exception error) {
            Log.Error("Savestate integration unavailable", error);
            return null;
        }
    }
}
