using System;
using InControl;
using R3;
using SpeedrunGym.Game.Hooks;

namespace SpeedrunGym.Game;

/// <summary>
/// A binding and the edges of its input. Patterns share the same stream and read
/// the current action set even when loading a save replaces it.
/// </summary>
internal abstract class Control(string label) {
    internal string Label { get; } = label;
    internal abstract bool IsHeld(HeroActions actions);

    internal Observable<ButtonChange> Events =>
        field ??= InputEvents.Observe(IsHeld, this == Move ? LandingHook.Landed.Events : null);

    // An edge is a source identity in the matcher. Reusing a button must never
    // open another input listener or turn a repeated press into a different action.
    internal Observable<ButtonChange> Presses => field ??= Events.Where(edge => edge.Pressed);
    internal Observable<ButtonChange> Releases => field ??= Events.Where(edge => !edge.Pressed);

    internal class Key(string label, Func<HeroActions, PlayerAction> resolve) : Control(label) {
        internal Func<HeroActions, PlayerAction> Resolve { get; } = resolve;
        internal override bool IsHeld(HeroActions actions) => Resolve(actions).IsPressed;
    }

    internal sealed class TimedKey(string label, Func<HeroActions, PlayerAction> resolve,
        Func<InputUpdate, bool> ready, Func<InputUpdate, bool>? queued = null) : Key(label, resolve) {
        internal InputTiming Timing { get; } = new(resolve, ready, queued);
        internal bool QueuesPress { get; } = queued != null;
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

    // CanJump consumes ledge grace in the air. The grounded branch has no side effects.
    internal static readonly TimedKey Jump = new("Jump", actions => actions.Jump,
        input => input.Hero.cState.onGround && input.Hero.CanJump());
    internal static readonly TimedKey Sprint = new("Sprint", actions => actions.Dash,
        input => input.Hero.CanDash(), input => input.DashQueued);
    internal static readonly TimedKey Attack = new("Attack", actions => actions.Attack, input => input.Hero.CanAttack());
    internal static readonly Key Bind = new("Bind", actions => actions.Cast);
    internal static readonly TimedKey Skill = new("Skill", actions => actions.QuickCast, input => input.CanCastSpear);
    internal static readonly Key Clawline = new("Clawline", actions => actions.SuperDash);
    internal static readonly Key Up = new("Up", actions => actions.Up);
    internal static readonly Key Down = new("Down", actions => actions.Down);
    internal static readonly Key Left = new("Left", actions => actions.Left);
    internal static readonly Key Right = new("Right", actions => actions.Right);
    internal static readonly Axis Move = new("Move", Left, Right, actions => actions.MoveVector.Vector.x);
}
