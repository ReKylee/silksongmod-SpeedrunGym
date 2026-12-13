using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using DebugMod.UI.CommandPalette;

namespace SpeedrunGym.Source;

/// DebugMod is a soft dependency: every method below touches DebugMod types and must only be called while it is
/// loaded. Mono JITs method bodies lazily, so the DebugMod assembly is only resolved when one of them runs.
///
/// DebugMod does not expose command-palette removal. Restart the game after reloading either plugin.
internal static class DebugModInterop {
    public const string PluginId = "io.github.hk-speedrunning.debugmod";

    public static bool Installed => BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(PluginId);

    public static CommandPaletteItem CreateAction(string title, Action execute)
        => new CommandPaletteItem.ActionItem(title, execute);

    public static CommandPaletteItem CreateAction(Func<string> title, Action execute)
        => new CommandPaletteItem.ActionItem(title, execute);

    public static CommandPaletteItem CreateToggle(string title, Func<bool> isEnabled, Action toggle)
        => new CommandPaletteItem.ToggleItem(title, isEnabled, toggle);

    public static CommandPaletteItem CreateSubmenu(string title, Func<IEnumerable<CommandPaletteItem>> getChildren)
        => new CommandPaletteItem.SubmenuItem(title, getChildren);

    public static void RegisterSubmenu(Func<string> title, Func<IEnumerable<CommandPaletteItem>> getChildren)
        => DebugMod.DebugMod.CommandPaletteRegistry.RegisterSubmenu(title, getChildren);

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void LogConsole(string message)
        => DebugMod.DebugMod.LogConsole(message);

}
