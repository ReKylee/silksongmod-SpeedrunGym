using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Game;
using SpeedrunGym.Game.Hooks;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.InputTiming;
using SpeedrunGym.Techniques.Movement;
using UnityEngine;

namespace SpeedrunGym.Movement;

/// <summary>
/// Tracks one ascent from the game's takeoff, apex and landing callbacks.
/// The ruler can stay visible after the measurement ends.
/// </summary>
internal sealed partial class HeightGuide(Settings settings) : IDisposable {
    private readonly List<StateMachine> stepGains = [];
    private DisposableBag subscriptions;
    private RulerSnapshot ruler;
    private float? pendingCloak;

    private Action<float?>? afterRise;

    /// <summary>
    /// Extra height in world units when no enabled technique already reports the gain.
    /// </summary>
    internal event Action<float>? StepGain;

    /// <summary>
    /// Call once at startup and again when the player changes the guides or tracked techniques.
    /// </summary>
    internal void Configure() {
        subscriptions.Clear();
        stepGains.Clear();
        Reset();
        if (!settings.Enabled.Value) return;
        if (settings.StepHeight.Value != StepJumpMode.Off) WatchStepGain();

        bool ground = settings.GroundGuide.Value || settings.PogoGuide.Value || settings.SprintGuide.Value;
        bool walls = AllWalls || settings[QueuedWallJump.Definition].Enabled.Value || settings[WallCling.Definition].Enabled.Value
            || settings[JumpRepress.Definition].Enabled.Value;
        if (!ground && !walls) return;

        if (ground) Listen(Moves.Jump.Events, Takeoff);
        Listen(Moves.WallJump.Events, Takeoff);
        Listen(Moves.Apex.Events, AtPeak);
        Listen(Moves.Landing.Events, _ => Land());
        Listen(HeightHooks.HazardDeath, _ => ClearFlight());
        Listen(HeightHooks.Collided, Collision);
        if (settings.PogoGuide.Value) Listen(HeightHooks.ThrustStarted, Thrust);
        if (settings.ShowCloak.Value) Listen(Control.Jump.Events, CloakPress);

        Listen(Moves.Slash.Events, Swing);
        Listen(Moves.PogoHit.Events, _ => Interrupt());
        Listen(Moves.Dash.Events, _ => Interrupt());
        Listen(Moves.Clawline.Events, _ => Interrupt());
        Listen(Moves.Casts.Events, _ => Interrupt());
        Listen(Moves.DoubleJump.Events, _ => {
            pendingCloak = null;
            Interrupt();
        });
        Listen(Moves.Float.Events, _ => {
            if (pendingCloak.HasValue) ruler = ruler with { Cloak = pendingCloak };
            pendingCloak = null;
            Interrupt();
        });
    }

    private void Listen<T>(Observable<T> events, Action<T> onNext) =>
        events.Subscribe(onNext, Log.Error, Log.Completed).AddTo(ref subscriptions);

    private void WatchStepGain() {
        if (settings[SprintJump.Definition].Enabled.Value) return;
        if (!settings[StepJump.Definition].Enabled.Value) {
            Watch(StepJump.Sequence.Select(step => step.Peak.RiseFrom(step.Launch)));
            Watch(StepJump.OnSprintRelease.Select(step => step.Peak.RiseFrom(step.Launch)));
        }
        bool lazy = settings[LazymanJump.Definition].Enabled.Value;
        if (lazy && settings.StepHeight.Value == StepJumpMode.OnlyStepjump) return;
        WatchHeld(StepJump.BufferedDip);
        WatchHeld(StepJump.ReleaseDip);

        void WatchHeld(Pattern<StepJump.Opening> opening) =>
            Watch(LazymanJump.Held(opening).Select(jump => jump.Peak.RiseFrom(jump.Launch))
                .Where(rise => !lazy || rise <= SprintJump.FullHeightMaximum));

        void Watch(Pattern<float> rise) {
            var machine = new StateMachine(rise.Length, feedback: false);
            Listen(machine.Compile(rise).Completed(), ReportGain);
            stepGains.Add(machine);
        }
    }

    private void ReportGain(float rise) {
        var mode = rise > SprintJump.FullHeightMaximum ? StepJumpMode.OnlyStepjump : StepJumpMode.WarnNonStepjump;
        if (settings.StepHeight.Value == StepJumpMode.EveryJump || settings.StepHeight.Value == mode)
            StepGain?.Invoke(rise - SprintJump.FullHeight);
    }

    private void CloakPress(ButtonChange change) {
        pendingCloak = null;
        if (!change.Pressed || change.Grounded || ruler.Takeoff is not { } origin) return;
        var hero = HeroController.UnsafeInstance;
        if (hero && hero!.playerData.hasBrolly) pendingCloak = hero.Bounds.min.y - origin;
    }

    private bool Right(bool facingRight) => settings.Side.Value switch {
        RulerSide.Behind => !facingRight,
        RulerSide.FacingSide => facingRight,
        _ => settings.Side.Value == RulerSide.Right
    };

    /// <summary>
    /// Returns the current markers by value. The game clears downspike recovery without a callback.
    /// </summary>
    internal RulerSnapshot Update(HeroController? hero) {
        // Clinging to the next wall can postpone FallCheck indefinitely.
        if (wallLaunch is { } launch && Time.timeAsDouble > StepJump.RiseWindow.DeadlineAfter(launch.Time))
            Finish(null);
        if (!hero || !settings.Enabled.Value) return default;
        if (!ruler.Visible) return settings.AlwaysShowLines.Value
            ? new RulerSnapshot { Visible = true, Right = Right(hero!.cState.facingRight) }
            : default;
        var state = hero!.cState;
        if (ruler.Pinned && !state.downSpikeAntic && !state.downSpiking && !state.downSpikeRecovery)
            ruler = ruler with { Pinned = false };
        return ruler;
    }

    /// <summary>
    /// Discard the active measurement and comparison heights when leaving the room.
    /// </summary>
    internal void Reset() {
        ClearFlight();
        physics = null;
        thrust = null;
        groundPeak = sprintPeak = wallPeak = pogoHeight = null;

        // A dip in one room must never finish with an unrelated launch in the next.
        foreach (var machine in stepGains) machine.Reset();
    }

    public void Dispose() {
        afterRise = null;
        subscriptions.Dispose();
        stepGains.Clear();
    }
}
