using System;
using BepInEx.Configuration;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;

namespace SpeedrunGym.Source.Moves;

// The first craw in Greymoor can dive on a chosen flap for repeatable practice.
internal static class ForceCrawPogo {
    internal static ConfigEntry<Mode> ModeSetting = null!;

    private static int decisionCount;
    private static FsmState? patchedState;
    private static SendRandomEventV4? patchedAction;
    private static int attackIndex;
    private static int shiftIndex;
    private static float[] originalWeights = [];
    private static int[] originalEventMax = [];
    private static int[] originalMissedMax = [];

    internal static void BindConfig(ConfigFile config) {
        if (ModeSetting is not null) ModeSetting.SettingChanged -= OnModeChanged;
        ModeSetting = config.Bind("Practice - Craw", "Dive timing", Mode.Normal,
            "Control the first craw in Greymoor. Normal keeps its random timing. Early dives on the first flap, Late1 on the second, and Late2 on the third.");
        ModeSetting.SettingChanged += OnModeChanged;
    }

    private static void OnModeChanged(object sender, EventArgs args) => Reset();

    internal static void Cleanup() {
        if (ModeSetting is not null) ModeSetting.SettingChanged -= OnModeChanged;
        Reset();
    }

    // Additive loads can leave the old craw alive, so restore it before dropping its references.
    internal static void OnSceneLoaded() => Reset();

    private static void Reset() {
        Restore();
        decisionCount = 0;
    }

    private static void Restore() {
        if (patchedAction is { } action) {
            for (int i = 0; i < Math.Min(action.weights.Length, originalWeights.Length); i++)
                action.weights[i].Value = originalWeights[i];
            for (int i = 0; i < Math.Min(action.eventMax.Length, originalEventMax.Length); i++)
                action.eventMax[i].Value = originalEventMax[i];
            for (int i = 0; i < Math.Min(action.missedMax.Length, originalMissedMax.Length); i++)
                action.missedMax[i].Value = originalMissedMax[i];
        }
        patchedAction = null;
        patchedState = null;
        originalWeights = [];
        originalEventMax = [];
        originalMissedMax = [];
    }

    internal static void OnEnterState(Fsm fsm, FsmState state) {
        if (ModeSetting.Value == Mode.Normal || state.Name != "Flap Move" || fsm.Name != "Behaviour") return;
        var owner = fsm.GameObject;
        if (!owner || owner.scene.name != "Greymoor_15" || owner.name != "Crow (3)") return;

        if (!ReferenceEquals(patchedState, state) && !Capture(state)) return;
        var action = patchedAction!;
        int target = ModeSetting.Value switch {
            Mode.Early => 1,
            Mode.Late1 => 2,
            Mode.Late2 => 3,
            _ => 0,
        };

        decisionCount++;
        bool dive = decisionCount >= target;
        if (dive) decisionCount = 0;
        int chosenEvent = dive ? attackIndex : shiftIndex;
        for (int i = 0; i < action.weights.Length; i++) action.weights[i].Value = i == chosenEvent ? 1f : 0f;
        foreach (var maximum in action.eventMax) maximum.Value = int.MaxValue;
        foreach (var maximum in action.missedMax) maximum.Value = int.MaxValue;
    }

    private static bool Capture(FsmState state) {
        Reset();
        SendRandomEventV4? action = null;
        foreach (var candidate in state.Actions) {
            if (candidate is not SendRandomEventV4 random) continue;
            action = random;
            break;
        }
        if (action is null || action.weights.Length != action.events.Length) return false;

        attackIndex = -1;
        shiftIndex = -1;
        for (int i = 0; i < action.events.Length; i++) {
            if (action.events[i].Name == "ATTACK") attackIndex = i;
            else if (action.events[i].Name == "SHIFT") shiftIndex = i;
        }
        if (attackIndex < 0 || shiftIndex < 0) return false;

        // Keep the authored values once per action, before changing any of its choices.
        originalWeights = Array.ConvertAll(action.weights, value => value.Value);
        originalEventMax = Array.ConvertAll(action.eventMax, value => value.Value);
        originalMissedMax = Array.ConvertAll(action.missedMax, value => value.Value);
        patchedAction = action;
        patchedState = state;
        return true;
    }

    internal enum Mode {
        Normal,
        Early,
        Late1,
        Late2,
    }
}
