using System;
using InControl;
using R3;
using SpeedrunGym.Game;
using SpeedrunGym.Game.Hooks;

namespace SpeedrunGym.Inputs;

/// <summary>
/// A binding and the edges of its input. Patterns share the same stream and read
/// the current action set even when loading a save replaces it.
/// </summary>
internal abstract class Control(string label) {
    internal string Label { get; } = label;
    internal abstract bool IsHeld(HeroActions actions);

    internal Observable<ButtonChange> Events => field ??= InputEvents.Observe(this);
    internal Move<ButtonChange> Pressed => field ??= new(Events.Where(edge => edge.Pressed), PressTiming, this.Press);
    internal Move<ButtonChange> Released => field ??= new(Events.Where(edge => !edge.Pressed), this.Release);

    // A queued press can start the wait for an action before the game confirms it.
    private protected virtual InputTiming? PressTiming => null;

    internal class Key(string label, Func<HeroActions, PlayerAction> resolve) : Control(label) {
        internal Func<HeroActions, PlayerAction> Resolve { get; } = resolve;
        internal override bool IsHeld(HeroActions actions) => Resolve(actions).IsPressed;
    }

    internal sealed class QueuedKey(string label, Func<HeroActions, PlayerAction> resolve,
        Func<InputUpdate, bool> ready, Func<InputUpdate, bool> queued) : Key(label, resolve) {
        internal InputTiming Timing => field ??= new(this, ready, queued);
        private protected override InputTiming PressTiming => Timing;
    }

    /// <summary>
    /// Show both bindings, but read the game's combined value. Opposing inputs can cancel.
    /// </summary>
    internal sealed class Axis(string label, Key negative, Key positive, Func<HeroActions, float> read) : Control(label) {
        internal Key Negative { get; } = negative;
        internal Key Positive { get; } = positive;
        internal Func<HeroActions, float> Read { get; } = read;
        internal override bool IsHeld(HeroActions actions) => Read(actions) != 0;
    }

    internal static readonly Key Jump = new("Jump", actions => actions.Jump);
    internal static readonly QueuedKey Sprint = new("Sprint", actions => actions.Dash,
        input => input.Hero.CanDash(), input => input.DashQueued);
    internal static readonly Key Attack = new("Attack", actions => actions.Attack);
    internal static readonly Key Bind = new("Bind", actions => actions.Cast);
    internal static readonly Key Skill = new("Skill", actions => actions.QuickCast);
    internal static readonly Key Clawline = new("Clawline", actions => actions.SuperDash);
    internal static readonly Key Up = new("Up", actions => actions.Up);
    internal static readonly Key Down = new("Down", actions => actions.Down);
    internal static readonly Key Left = new("Left", actions => actions.Left);
    internal static readonly Key Right = new("Right", actions => actions.Right);
    internal static readonly Axis Move = new("Move", Left, Right, actions => actions.MoveVector.Vector.x);
}
