using System;
using System.Reflection;
using BepInEx.Bootstrap;

namespace SpeedrunGym.Game;

// An in-room restore has no scene callback. DebugMod is optional.
internal sealed class SaveStates(Action reset) : IDisposable {
    private EventInfo? beforeLoad;
    private Delegate? handler;

    internal void Connect() {
        if (!Chainloader.PluginInfos.TryGetValue("io.github.hk-speedrunning.debugmod", out var mod) || !mod.Instance) return;
        var type = mod.Instance.GetType().Assembly.GetType("DebugMod.SaveStates.SaveState");
        beforeLoad = type?.GetEvent("BeforeLoad");
        if (beforeLoad?.EventHandlerType is not { } signature) return;
        Action<object> callback = Restore;
        handler = callback.Method.CreateDelegate(signature, this);
        beforeLoad.AddEventHandler(null, handler);
    }

    private void Restore(object _) {
        try { reset(); }
        catch (Exception error) { Log.Error("Could not reset after loading a savestate", error); }
    }

    public void Dispose() {
        if (handler != null) beforeLoad?.RemoveEventHandler(null, handler);
        handler = null;
    }
}
