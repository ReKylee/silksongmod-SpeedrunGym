using System;
using InControl;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game;

internal static class GameBindings {
    private static readonly Control[] controls = (Control[])Enum.GetValues(typeof(Control));
    private static readonly Control[] buttons = Array.FindAll(controls, key => key != Control.Move);
    internal static ReadOnlySpan<Control> Buttons => buttons;
    internal static int ControlCount => controls.Length;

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

    internal static bool LogicalHeld(HeroController hero, Control key) =>
        Resolve(hero.inputHandler.inputActions, key).IsPressed;

    internal static bool Vertical(HeroController hero) => LogicalHeld(hero, Control.Up) || LogicalHeld(hero, Control.Down);

    internal static bool LogicalPressed(HeroController hero, Control key) => Resolve(hero.inputHandler.inputActions, key).WasPressed;

    internal static bool AcceptsInput(HeroController hero) =>
        hero.isGameplayScene && hero.acceptingInput && !hero.controlReqlinquished && !hero.IsInputBlocked()
        && !hero.IsPaused() && InteractManager.BlockingInteractable == null;

    internal static bool Queued(HeroController hero, QueuedAction key) {
        if (key == QueuedAction.Jump) return hero.jumpQueuing;
        if (key == QueuedAction.Attack && hero.startWithAttack || key == QueuedAction.Dash && hero.startWithDash) return true;
        bool live = key switch {
            QueuedAction.Attack => hero.attackQueuing && hero.attackQueueSteps <= hero.ATTACK_QUEUE_STEPS,
            QueuedAction.Dash => hero.dashQueuing && hero.dashQueueSteps <= hero.DASH_QUEUE_STEPS,
            QueuedAction.QuickCast => hero.toolThrowQueueing && hero.toolThrowQueueSteps <= hero.TOOLTHROW_QUEUE_STEPS,
            _ => throw new ArgumentOutOfRangeException(nameof(key))
        };
        return live && Resolve(hero.inputHandler.inputActions, (Control)key) is { IsPressed: true, WasPressed: false };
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
    private readonly ButtonTracker[] buttons = new ButtonTracker[GameBindings.ControlCount];
    private readonly Control[] keys = new Control[GameBindings.Buttons.Length];
    private int count;
    private bool readMovement;

    internal float Horizontal { get; private set; }
    internal ButtonState this[Control key] => Button(key).Current;

    private ref ButtonTracker Button(Control key) {
        if (key == Control.Move) throw new ArgumentOutOfRangeException(nameof(key), "Read movement through Horizontal.");
        return ref buttons[(int)key];
    }

    internal void Configure(Watch watch) {
        count = 0;
        readMovement = (watch & Watch.Move) != 0;
        if (!readMovement) Horizontal = 0;
        foreach (var key in GameBindings.Buttons) {
            if (((int)watch & (1 << (int)key)) != 0) keys[count++] = key;
            else buttons[(int)key] = default;
        }
    }

    internal void Sample(HeroController hero) {
        if (readMovement) Horizontal = GameBindings.Horizontal(hero);
        if (count == 0) return;
        var actions = hero.inputHandler.inputActions;
        for (int i = 0; i < count; ++i) {
            var key = keys[i];
            var action = GameBindings.Resolve(actions, key);
            var raw = GameBindings.Physical(action);
            buttons[(int)key].Sample(raw ?? action.IsPressed, raw.HasValue);
        }
    }

    internal ActionSample Check(HeroController hero, QueuedAction key, bool allowed) {
        bool ready = key switch {
            QueuedAction.Attack => allowed && hero.CanAttack(),
            QueuedAction.Dash => allowed && hero.CanDash(),
            _ => throw new ArgumentOutOfRangeException(nameof(key))
        };
        return new(ready, GameBindings.Queued(hero, key),
            this[(Control)key].Pressed || GameBindings.LogicalPressed(hero, (Control)key));
    }

    internal bool Cleared(Control key) => Button(key).Cleared();

    internal void Reset() {
        Array.Clear(buttons, 0, buttons.Length);
        Horizontal = 0;
    }
}
