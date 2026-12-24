using HarmonyLib;

namespace SpeedrunGym.Game;

[HarmonyPatch, HarmonyWrapSafe]
internal static class AbilityHooks {
    [HarmonyPostfix, HarmonyPatch(typeof(PlayerData), nameof(PlayerData.SetupExistingPlayerData))]
    private static void SaveLoaded() => Runtime.Context?.AbilitiesChanged();

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerData), nameof(PlayerData.SetBool))]
    private static void BoolSet(string boolName) => VariableSet(boolName);

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerData), nameof(PlayerData.OnUpdatedVariable))]
    private static void VariableSet(string variableName) {
        if (variableName is nameof(PlayerData.hasDash) or nameof(PlayerData.hasWalljump) or nameof(PlayerData.hasBrolly)
            or nameof(PlayerData.hasDoubleJump) or nameof(PlayerData.hasHarpoonDash))
            Runtime.Context?.AbilitiesChanged();
    }

    [HarmonyPostfix, HarmonyPatch(typeof(PlayerData), nameof(PlayerData.GetAllPowerups))]
    private static void PowerupsGranted() => Runtime.Context?.AbilitiesChanged();

    [HarmonyPostfix, HarmonyPatch(typeof(ToolItemManager), nameof(ToolItemManager.IncrementVersion))]
    private static void EquipmentChanged() => Runtime.Context?.AbilitiesChanged();
}
