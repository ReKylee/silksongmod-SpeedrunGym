using System;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SpeedrunGym.Game;

namespace SpeedrunGym.Tools;

internal sealed class CrawEncounter(Settings settings) {
    private FlapChoices? choices;
    private int flaps;

    internal void OnState(Fsm fsm, FsmState state) {
        if (state.Name != "Flap Move" || fsm.Name != "Behaviour" || settings.Craw.Value == CrawMode.Normal) return;
        var crow = fsm.GameObject;
        if (!crow || crow.scene.name != "Greymoor_15" || crow.name != "Crow (3)") return;

        if (choices == null || !ReferenceEquals(choices.State, state)) {
            Reset();
            choices = FlapChoices.Find(state);
            if (choices == null) return;
        }

        int target = settings.Craw.Value switch {
            CrawMode.Late1 => 2,
            CrawMode.Late2 => 3,
            _ => 1
        };
        bool dive = ++flaps >= target;
        choices.Select(dive);
        if (dive) flaps = 0;
    }

    internal void Reset() {
        choices?.Restore();
        choices = null;
        flaps = 0;
    }

    // Restore the actual fields we edited even if an additive load replaced the active crow.
    private sealed class FlapChoices {
        private readonly (FsmFloat Weight, float Original)[] weights;
        private readonly (FsmInt Limit, int Original)[] limits;
        private readonly int attack, shift;
        private int selected;

        internal FsmState State { get; }

        private FlapChoices(FsmState state, SendRandomEventV4 action, int attack, int shift) {
            State = state;
            this.attack = attack;
            this.shift = shift;
            weights = Array.ConvertAll(action.weights, value => (value, value.Value));
            limits = new (FsmInt, int)[action.eventMax.Length + action.missedMax.Length];
            int index = 0;
            foreach (var limit in action.eventMax) limits[index++] = (limit, limit.Value);
            foreach (var limit in action.missedMax) limits[index++] = (limit, limit.Value);
        }

        internal static FlapChoices? Find(FsmState state) {
            foreach (var candidate in state.Actions) {
                if (candidate is not SendRandomEventV4 action || action.events.Length != action.weights.Length) continue;
                int attack = Array.FindIndex(action.events, item => item.Name == "ATTACK");
                int shift = Array.FindIndex(action.events, item => item.Name == "SHIFT");
                if (attack >= 0 && shift >= 0) return new(state, action, attack, shift);
            }
            return null;
        }

        internal void Select(bool dive) {
            selected = dive ? attack : shift;
            for (int i = 0; i < weights.Length; i++) weights[i].Weight.Value = i == selected ? 1f : 0f;
            foreach (var item in limits) item.Limit.Value = int.MaxValue;
        }

        internal void Restore() {
            for (int i = 0; i < weights.Length; i++) {
                var (weight, original) = weights[i];
                if (weight.Value == (i == selected ? 1f : 0f)) weight.Value = original;
            }
            foreach (var (limit, original) in limits)
                if (limit.Value == int.MaxValue) limit.Value = original;
        }
    }
}
