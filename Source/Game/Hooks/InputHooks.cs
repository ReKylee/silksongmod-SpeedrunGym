using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using InControl;

namespace SpeedrunGym.Game;

[HarmonyPatch(typeof(PlayerAction), "UpdateBindings")]
internal static class InputHooks {
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> OnChange(IEnumerable<CodeInstruction> instructions) {
        // InControl writes activeDevice only when this action's committed value changed.
        bool found = false;
        foreach (var instruction in instructions) {
            yield return instruction;
            if (instruction.opcode != OpCodes.Stfld || instruction.operand is not FieldInfo { Name: "activeDevice" }) continue;
            found = true;
            yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return CodeInstruction.Call(typeof(Runtime), nameof(Runtime.InputChanged));
        }
        if (!found) throw new InvalidOperationException("InControl action change branch was not found.");
    }
}
