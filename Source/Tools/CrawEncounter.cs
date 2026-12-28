using System;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using SpeedrunGym.Configuration;

namespace SpeedrunGym.Tools;

/// <summary>
/// Controls the first Craw's dive in Greymoor. The normal setting leaves the game's random choice intact.
/// </summary>
internal sealed class CrawEncounter(Settings settings) {
    private SendRandomEventV4? encounter;
    private int flaps;

    internal void Reset() {
        encounter = null;
        flaps = 0;
    }

    [HarmonyPatch(typeof(SendRandomEventV4), nameof(SendRandomEventV4.OnEnter))]
    internal static class DiveChoice {
        internal static Func<SendRandomEventV4, bool>? Choose;

        [HarmonyPrefix]
        private static bool BeforeChoice(SendRandomEventV4 __instance, bool __runOriginal) {
            if (!__runOriginal || __instance.State.Name != "Flap Move" || __instance.Fsm.Name != "Behaviour") return true;
            return Choose?.Invoke(__instance) != true;
        }
    }

    internal bool ChooseDive(SendRandomEventV4 choice) {
        var mode = settings.Craw.Value;
        if (mode == CrawMode.Normal || choice.activeBool is { IsNone: false, Value: false }) return false;
        var crow = choice.Owner;
        if (!crow || crow.scene.name != "Greymoor_15" || crow.name != "Crow (3)") return false;

        if (!ReferenceEquals(encounter, choice)) {
            encounter = choice;
            flaps = 0;
        }

        int diveOn = mode switch {
            CrawMode.Late1 => 2,
            CrawMode.Late2 => 3,
            _ => 1
        };
        bool dive = flaps + 1 >= diveOn;
        string name = dive ? "ATTACK" : "SHIFT";
        // Dispatch the existing event without editing PlayMaker's weights or streak limits.
        foreach (var option in choice.events) {
            if (option.Name != name) continue;
            flaps = dive ? 0 : flaps + 1;
            choice.Fsm.Event(option);
            choice.Finish();
            return true;
        }
        return false;
    }
}
