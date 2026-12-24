using System;
using System.Collections.Generic;
using InControl;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using UnityEngine;

namespace SpeedrunGym.Inputs;

internal sealed class PlayerInputs : IDisposable {
    internal readonly Control<JumpLaunch> Jump = new("Jump");
    internal readonly Control<DashMove> Dash = new("Dash", "Sprint", Ability.Dash);
    internal readonly Control<Swing> Attack = new("Attack");
    internal readonly Control<Tick> Cast = new("Cast", "Bind", Ability.Bind);
    internal readonly Control QuickCast = new("Quick Cast", "Skill");
    internal readonly Control<Tick> Harpoon = new("Super Dash", "Clawline", Ability.Clawline);
    internal readonly Control Up = new("Up");
    internal readonly Control Down = new("Down");
    internal readonly Control Left = new("Left");
    internal readonly Control Right = new("Right");
    internal readonly Control Move = new(null, "Move");

    internal Signal<Tick> WallJumped { get; } = new();
    internal Signal<Tick> ScriptedJumped { get; } = new();
    internal Signal<Tick> SprintStarted { get; }
    internal Signal<Tick> SprintStopped { get; } = new();
    internal Signal<Tick> SprintAttack { get; }
    internal ActionTiming DownAttack { get; } = new();

    internal Signal<Swing> Pogo { get; }
    internal Signal<Swing> Needle { get; }
    internal Signal<Swing> SideSlash { get; }
    internal Signal<Swing> VerticalSlash { get; }
    internal Signal<DashMove> DownDash { get; }
    internal Signal<DashMove> ForwardDash { get; }

    internal PlayerInputs() {
        SprintStarted = new(Prompt.Hold(Dash));
        SprintAttack = new(Prompt.Press(Attack));
        (Pogo, Needle) = Attack.Performed.Split(swing => swing.Downward, Ability.None, Prompt.Press(Down), Prompt.With(Attack));
        (SideSlash, VerticalSlash) = Attack.Performed.Split(swing => swing.Sideways);
        (DownDash, ForwardDash) = Dash.Performed.Split(dash => dash.Downward, Ability.DownDash, Prompt.Press(Down), Prompt.With(Dash));
    }

    private readonly HashSet<Control> watched = [];
    private Dictionary<PlayerAction, Control> bound = null!;
    private InputHandler? handler;
    private HeroActions? actions;
    private int revision;

    private readonly List<Control> changes = [];
    internal BindingSourceType Source => handler ? handler!.lastActiveController : default;
    internal float Horizontal => actions?.MoveVector.Vector.x ?? 0;
    internal bool Vertical => Up.Held || Down.Held;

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
                pair.Value.Binding = null;
            }
            bound.Clear();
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
        if (key.Binding == null && actions.GetPlayerActionByName(key.ActionName) is { } action) {
            bound.Add(action, key);
            key.Binding = action;
            action.OnBindingsChanged += Rebound;
        }
        return key.Binding;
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
            key.Reset();
            return;
        }

        int now = Time.frameCount;
        if (!key.Changed(now)) return;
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

    private static bool AcceptsInput(HeroController hero) =>
        hero.isGameplayScene && hero.acceptingInput && !hero.controlReqlinquished && !hero.IsInputBlocked()
        && !hero.IsPaused() && InteractManager.BlockingInteractable == null;

    private ActionSample DashInput(HeroController hero, bool allowed) {
        var state = Dash.State;
        bool queued = hero.startWithDash || state.Buffered && hero.dashQueuing && hero.dashQueueSteps <= hero.DASH_QUEUE_STEPS;
        return new(allowed && hero.CanDash(), queued, state.Pressed);
    }

    private ActionSample AttackInput(HeroController hero, bool allowed) {
        var state = Attack.State;
        bool queued = hero.startWithAttack || state.Buffered && hero.attackQueuing && hero.attackQueueSteps <= hero.ATTACK_QUEUE_STEPS;
        return new(allowed && hero.CanAttack(), queued, state.Pressed);
    }

    internal ActionSample SkillInput(HeroController hero, bool ready, bool consuming, out bool expired) {
        var state = QuickCast.State;
        bool buffered = hero.toolThrowQueueing && state.Held;
        expired = buffered && hero.toolThrowQueueSteps > hero.TOOLTHROW_QUEUE_STEPS;
        // The default overload selects a tool and can trigger failure feedback.
        bool available = ready && (consuming || AcceptsInput(hero) && hero.CanThrowTool(false));
        return new(available, buffered && !expired && !state.Pressed, state.Pressed);
    }

    internal bool JumpBuffered(HeroController hero) =>
        Jump.Held && hero.jumpQueuing && hero.jumpQueueSteps <= hero.JUMP_QUEUE_STEPS;

    internal bool TimingActive => Dash.Timing.Active || Attack.Timing.Active || DownAttack.Active;

    internal void CheckQueues(HeroController hero, Tick now) {
        bool allowed = AcceptsInput(hero);
        if (Dash.Timing.Active) Dash.Timing.Sample(now, DashInput(hero, allowed));
        if (!Attack.Timing.Active && !DownAttack.Active) return;
        var attack = AttackInput(hero, allowed);
        if (Attack.Timing.Active) Attack.Timing.Sample(now, attack);
        if (DownAttack.Active) {
            bool possible = attack.Available && !hero.cState.onGround && (Down.Held || hero.CanDownAttack());
            DownAttack.Sample(now, attack.Qualify(possible, Down.Held));
        }
    }

    // An action can open the next timing window after the game's queue check.
    internal void OnJump(HeroController hero, Tick now, bool sprint) {
        Jump.Performed.Emit(new(now, sprint, Jump.State.Pressed && Dash.State.Pressed));
        if (Dash.Timing.Start?.Frame == now.Frame)
            Dash.Timing.Sample(now, DashInput(hero, AcceptsInput(hero)));
        if (DownAttack.Active && Down.Held) DownAttack.Sample(now, AttackInput(hero, false));
    }

    internal void OnDash(HeroController hero, Tick now, bool airborne, float cooldown, bool protectedAtDash) {
        var state = hero.cState;
        if (!state.dashing && !state.airDashing && !state.isSprinting) return;
        bool ground = !airborne && state.onGround && !state.airDashing;
        Dash.Performed.Emit(new(now, airborne || state.airDashing, ground, hero.dashingDown, state.facingRight,
            state.isBinding, protectedAtDash, cooldown, hero.attack_cooldown < cooldown));
        if (Attack.Timing.Start?.Frame == now.Frame)
            Attack.Timing.Sample(now, AttackInput(hero, hero.dashingDown && AcceptsInput(hero)));
    }

    internal void OnAttack(HeroController hero, Tick now, Direction direction) {
        Attack.Performed.Emit(new(now, direction, !hero.cState.onGround, hero.cState.facingRight, hero.attack_cooldown));
        if (direction != Direction.Down) return;
        if (Dash.Timing.Start?.Frame == now.Frame) Dash.Timing.Sample(now, DashInput(hero, false));
    }

    internal void Reset() {
        changes.Clear();
        foreach (var key in watched) key.Reset();
    }

    public void Dispose() {
        InputHandler.OnUpdateHeroActions -= Attach;
        Attach(null);
    }
}

internal enum Edge { None, Pressed, Released }

internal readonly struct ControlState(bool held, Edge edge = Edge.None) {
    internal bool Held { get; } = held;
    internal Edge Edge { get; } = edge;
    internal bool Pressed => Edge == Edge.Pressed;
    internal bool Buffered => Held && !Pressed;
}

internal sealed class Control<T> : Control {
    internal Signal<T> Performed { get; }

    internal Control(string actionName, string? label = null, Ability requires = Ability.None)
        : base(actionName, label, requires) => Performed = new(Prompt.Press(this));
}

internal class Control {
    private ControlState state;
    private int? frame;

    internal PlayerAction? Binding;
    private bool BoundValue => Binding?.IsPressed == true;
    internal int? PendingFrame { get; private set; }
    internal ControlState State => At(Time.frameCount);
    internal string? ActionName { get; }
    internal string Label { get; }
    internal Ability Requires { get; }
    private ActionTiming? timing;
    internal ActionTiming Timing => timing ??= new();
    internal bool Held => state.Held;
    internal Signal<Tick> Pressed { get; }
    internal Signal<Tick> Released { get; }

    internal Control(string? actionName, string? label = null, Ability requires = Ability.None) {
        ActionName = actionName;
        Label = label ?? actionName!;
        Requires = requires;
        Pressed = new(Prompt.Press(this));
        Released = new(Prompt.Release(this));
    }

    internal ControlState At(int now) => frame == now ? state : new(Held);

    internal bool Changed(int now) {
        Commit(now, BoundValue);
        if (PendingFrame == now || state.Edge == Edge.None) return false;
        PendingFrame = now;
        return true;
    }

    // Multiple InControl commits can precede one hero update. Only the net change is an edge.
    internal void Commit(int now, bool held) {
        bool previous = frame == now && state.Edge != Edge.None ? !Held : Held;
        state = new(held, held == previous ? Edge.None : held ? Edge.Pressed : Edge.Released);
        frame = now;
    }

    internal void Reset() {
        PendingFrame = frame = null;
        state = new(BoundValue);
    }
}

internal readonly struct Prompt(Control? key, string cue = "", bool together = false) {
    internal Control? Key => key;
    internal bool Together => together;
    internal string Label => key?.Label ?? cue;
    internal string Cue => key == null ? "" : cue;

    internal static Prompt Press(Control key, string cue = "") => new(key, cue);
    internal static Prompt With(Control key, string cue = "") => new(key, cue, true);
    internal static Prompt Hold(Control key) => new(key, "hold");
    internal static Prompt Release(Control key) => new(key, "release");
    internal static Prompt Note(string text) => new(null, text);
}
