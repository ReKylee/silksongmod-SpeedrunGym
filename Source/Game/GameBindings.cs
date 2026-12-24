using System;
using InControl;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game;

internal static class GameBindings {
    internal static PlayerAction Resolve(HeroActions actions, Control key) => key switch {
        Control.Jump => actions.Jump,
        Control.Dash => actions.Dash,
        Control.Attack => actions.Attack,
        Control.Cast => actions.Cast,
        Control.QuickCast => actions.QuickCast,
        Control.Harpoon => actions.SuperDash,
        Control.Up => actions.Up,
        Control.Down => actions.Down,
        Control.Left => actions.Left,
        Control.Right => actions.Right,
        _ => throw new ArgumentOutOfRangeException(nameof(key))
    };

    internal static float Horizontal(HeroController hero) => hero.inputHandler.inputActions.MoveVector.Vector.x;

    internal static bool Held(HeroController hero, Control key) =>
        key == Control.Move ? Horizontal(hero) != 0 : Resolve(hero.inputHandler.inputActions, key).IsPressed;

    internal static bool Vertical(HeroController hero) => Held(hero, Control.Up) || Held(hero, Control.Down);

    internal static bool Pressed(HeroController hero, Control key) => Resolve(hero.inputHandler.inputActions, key).WasPressed;

    internal static bool AcceptsInput(HeroController hero) =>
        hero.isGameplayScene && hero.acceptingInput && !hero.controlReqlinquished && !hero.IsInputBlocked()
        && !hero.IsPaused() && InteractManager.BlockingInteractable == null;

    internal static bool Queued(HeroController hero, Control key) {
        if (key == Control.Jump) return hero.jumpQueuing;
        if (key == Control.Attack && hero.startWithAttack || key == Control.Dash && hero.startWithDash) return true;
        bool live = key switch {
            Control.Attack => hero.attackQueuing && hero.attackQueueSteps <= hero.ATTACK_QUEUE_STEPS,
            Control.Dash => hero.dashQueuing && hero.dashQueueSteps <= hero.DASH_QUEUE_STEPS,
            Control.QuickCast => hero.toolThrowQueueing && hero.toolThrowQueueSteps <= hero.TOOLTHROW_QUEUE_STEPS,
            _ => false
        };
        return live && Resolve(hero.inputHandler.inputActions, key) is { IsPressed: true, WasPressed: false };
    }

    // Consuming the logical action does not necessarily release its physical binding.
    internal static bool? Physical(PlayerAction action) {
        var device = action.Device ?? InputManager.ActiveDevice;
        var bindings = action.Bindings;
        bool complete = bindings.Count > 0;
        for (int i = 0; i < bindings.Count; ++i) {
            var binding = bindings[i];
            bool known = binding.BindingSourceType is BindingSourceType.KeyBindingSource or BindingSourceType.MouseBindingSource
                || binding.BindingSourceType == BindingSourceType.DeviceBindingSource && device != null;
            if (!known) complete = false;
            else if (binding.GetState(device)) return true;
        }
        return complete ? false : null;
    }
}

internal sealed class PlayerInputs {
    private readonly ButtonTracker[] buttons = new ButtonTracker[(int)Control.Move];
    private readonly Control[] keys = new Control[(int)Control.Move];
    private int count;

    internal float Horizontal { get; private set; }
    internal ButtonState this[Control key] => buttons[(int)key].Current;
    internal bool Held(Control key) => this[key].Held;
    internal bool Pressed(Control key) => this[key].Pressed;
    internal bool Released(Control key) => this[key].Released;

    internal void Configure(Watch watch) {
        count = 0;
        for (int i = 0; i < keys.Length; ++i) {
            if (((int)watch & (1 << i)) != 0) keys[count++] = (Control)i;
            else buttons[i] = default;
        }
    }

    internal void Sample(HeroController hero) {
        Horizontal = GameBindings.Horizontal(hero);
        for (int i = 0; i < count; ++i) {
            var key = keys[i];
            var action = GameBindings.Resolve(hero.inputHandler.inputActions, key);
            var raw = GameBindings.Physical(action);
            buttons[(int)key].Sample(raw ?? action.IsPressed, raw.HasValue);
        }
    }

    internal ActionSample Check(HeroController hero, Control key, bool allowed) {
        bool ready = allowed && (key == Control.Attack ? hero.CanAttack() : hero.CanDash());
        return new(ready, GameBindings.Queued(hero, key),
            Pressed(key) || GameBindings.Pressed(hero, key));
    }

    internal bool Cleared(Control key) => buttons[(int)key].Cleared();

    internal void Reset() {
        Array.Clear(buttons, 0, buttons.Length);
        Horizontal = 0;
    }
}
