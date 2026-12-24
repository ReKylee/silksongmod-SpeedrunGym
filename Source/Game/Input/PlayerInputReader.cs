using System;
using System.Collections.Generic;
using InControl;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using UnityEngine;

namespace SpeedrunGym.Game;

internal sealed class PlayerInputReader(PracticeInputs inputs) : IDisposable {
    private readonly HashSet<Control> watched = [];
    private Dictionary<PlayerAction, Control> bound = null!;
    private readonly Dictionary<Control, PlayerAction> bindings = [];
    private InputHandler? handler;
    private HeroActions? actions;
    private int revision;
    private int? attackCooldownResetFrame;

    private readonly List<Control> changes = [];
    internal PracticeInputs Inputs => inputs;
    internal BindingSourceType Source => handler ? handler!.lastActiveController : default;
    internal float Horizontal => actions?.MoveVector.Vector.x ?? 0;
    internal bool Vertical => inputs.Up.Held || inputs.Down.Held;

    internal void Connect() {
        bound = [];
        InputHandler.OnUpdateHeroActions += Attach;
    }

    internal void Configure(IEnumerable<Control> controls) {
        watched.Clear();
        watched.UnionWith(controls);
        var input = InputHandler.SilentInstance;
        Attach(input ? input.inputActions : null);
    }

    private void Attach(HeroActions? next) {
        if (!ReferenceEquals(actions, next)) {
            if (handler) handler!.RefreshActiveControllerEvent -= Invalidate;
            foreach (var pair in bound) {
                pair.Key.OnBindingsChanged -= Rebound;
            }
            bound.Clear();
            bindings.Clear();
            actions = next;
            handler = next == null ? null : InputHandler.SilentInstance;
            if (handler) handler!.RefreshActiveControllerEvent += Invalidate;
            Invalidate();
        }
        foreach (var key in watched) Binding(key);
        Reset();
    }

    internal PlayerAction? Binding(Control key) {
        if (actions == null || key.ActionName == null) return null;
        if (!bindings.TryGetValue(key, out var action) &&
            actions.GetPlayerActionByName(key.ActionName) is { } found) {
            action = found;
            action.OnBindingsChanged += Rebound;
            bound.Add(action, key);
            bindings.Add(key, action);
        }
        return action;
    }

    private void Invalidate() => revision++;

    private void Rebound() {
        Invalidate();
        Reset();
    }

    internal bool BindingsChanged(ref int displayed) {
        if (displayed == revision) return false;
        displayed = revision;
        return true;
    }

    internal void Changed(PlayerAction action) {
        if (!bound.TryGetValue(action, out var key) || !watched.Contains(key)) return;
        if (actions == null || !actions.Enabled || actions.IsListeningForBinding) {
            key.Reset(BoundValue(key));
            return;
        }

        int now = Time.frameCount;
        if (!key.Changed(now, BoundValue(key))) return;
        if (changes.Count > 0 && changes[0].PendingFrame != now) changes.Clear();
        changes.Add(key);
    }

    internal void Publish(Tick now) {
        if (changes.Count == 0) return;
        int frame = Time.frameCount;
        foreach (var button in changes) {
            switch (button.At(frame).Edge) {
                case Edge.Pressed: button.Pressed.Emit(now); break;
                case Edge.Released: button.Released.Emit(now); break;
            }
        }
        changes.Clear();
    }

    private bool BoundValue(Control key) => bindings.TryGetValue(key, out var action) && action.IsPressed;

    private static bool AcceptsInput(HeroController hero) =>
        hero.isGameplayScene && hero.acceptingInput && !hero.controlReqlinquished && !hero.IsInputBlocked()
        && !hero.IsPaused() && InteractManager.BlockingInteractable == null;

    private ActionSample DashInput(HeroController hero, bool allowed) {
        var state = inputs.Dash.At(Time.frameCount);
        bool queued = hero.startWithDash || state.Buffered && hero.dashQueuing && hero.dashQueueSteps <= hero.DASH_QUEUE_STEPS;
        return new(allowed && hero.CanDash(), queued, state.Pressed);
    }

    private ActionSample AttackInput(HeroController hero, bool allowed) {
        var state = inputs.Attack.At(Time.frameCount);
        bool queued = hero.startWithAttack || state.Buffered && hero.attackQueuing && hero.attackQueueSteps <= hero.ATTACK_QUEUE_STEPS;
        return new(allowed && hero.CanAttack(), queued, state.Pressed);
    }

    internal ActionSample SkillInput(HeroController hero, bool ready, bool consuming, out bool expired) {
        var state = inputs.QuickCast.At(Time.frameCount);
        bool buffered = hero.toolThrowQueueing && state.Held;
        expired = buffered && hero.toolThrowQueueSteps > hero.TOOLTHROW_QUEUE_STEPS;
        // The default overload selects a tool and can trigger failure feedback.
        bool available = ready && (consuming || AcceptsInput(hero) && hero.CanThrowTool(false));
        return new(available, buffered && !expired && !state.Pressed, state.Pressed);
    }

    internal bool JumpBuffered(HeroController hero) =>
        inputs.Jump.Held && hero.jumpQueuing && hero.jumpQueueSteps <= hero.JUMP_QUEUE_STEPS;

    internal bool TimingActive => inputs.Dash.Timing.Active || inputs.Attack.Timing.Active || inputs.DownAttack.Active;

    internal void CheckQueues(HeroController hero, Tick now) {
        bool allowed = AcceptsInput(hero);
        if (inputs.Dash.Timing.Active) inputs.Dash.Timing.Sample(now, DashInput(hero, allowed));
        if (!inputs.Attack.Timing.Active && !inputs.DownAttack.Active) return;
        var attack = AttackInput(hero, allowed);
        if (inputs.Attack.Timing.Active) inputs.Attack.Timing.Sample(now, attack);
        if (inputs.DownAttack.Active) {
            bool possible = attack.Available && !hero.cState.onGround &&
                (inputs.Down.Held || hero.CanDownAttack());
            inputs.DownAttack.Sample(now, attack.Qualify(possible, inputs.Down.Held));
        }
    }

    // An action can open the next timing window after the game's queue check.
    internal void OnJump(HeroController hero, Tick now, bool sprint) {
        inputs.Jump.Performed.Emit(new(now, sprint,
            inputs.Jump.At(now.Frame).Pressed && inputs.Dash.At(now.Frame).Pressed));
        if (inputs.Dash.Timing.Start?.Frame == now.Frame)
            inputs.Dash.Timing.Sample(now, DashInput(hero, AcceptsInput(hero)));
        if (inputs.DownAttack.Active && inputs.Down.Held)
            inputs.DownAttack.Sample(now, AttackInput(hero, false));
    }

    internal void OnDash(HeroController hero, Tick now, bool airborne, float cooldown, bool protectedAtDash) {
        var state = hero.cState;
        if (!state.dashing && !state.airDashing && !state.isSprinting) return;
        bool ground = !airborne && state.onGround && !state.airDashing;
        inputs.Dash.Performed.Emit(new(now, airborne || state.airDashing, ground, hero.dashingDown, state.facingRight,
            state.isBinding, protectedAtDash, cooldown,
            attackCooldownResetFrame == now.Frame || hero.attack_cooldown < cooldown));
        if (inputs.Attack.Timing.Start?.Frame == now.Frame)
            inputs.Attack.Timing.Sample(now, AttackInput(hero, hero.dashingDown && AcceptsInput(hero)));
    }

    internal void OnAttackCooldownReset(HeroController hero, Tick now, bool airborne, float before) {
        if (!airborne || before <= 0 || hero.attack_cooldown >= before || attackCooldownResetFrame == now.Frame) return;
        attackCooldownResetFrame = now.Frame;
        inputs.AttackCooldownReset.Emit(now);
    }

    internal void OnAttack(HeroController hero, Tick now, Direction direction) {
        inputs.Attack.Performed.Emit(new(now, direction, !hero.cState.onGround,
            hero.cState.facingRight, hero.attack_cooldown));
        if (direction != Direction.Down) return;
        if (inputs.Dash.Timing.Start?.Frame == now.Frame)
            inputs.Dash.Timing.Sample(now, DashInput(hero, false));
    }

    internal void Reset() {
        changes.Clear();
        foreach (var key in watched) key.Reset(BoundValue(key));
    }

    public void Dispose() {
        InputHandler.OnUpdateHeroActions -= Attach;
        Attach(null);
    }
}
