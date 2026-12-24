using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Movement;

// The sampled queue is shared. Its first opportunity and lifetime belong to the subscriber.
internal sealed class JumpWindow(TechniqueState move) {
    internal ActionWindow Next;
    internal bool Entering;
    internal bool Active => Entering || Next.Active;
    internal bool Enabled => move.Active;
    internal event Action? Cleared;

    internal void Reset() {
        if (!Active) return;
        Next = default;
        Entering = false;
        move.Cancel();
        Cleared?.Invoke();
    }
}

internal sealed class JumpActions {
    private readonly List<JumpWindow> air = [], dive = [], entry = [];

    internal LedgeGrace Ledge { get; } = new();
    internal ThrustLanding Neutral { get; } = new();
    internal MantleContact Vault { get; } = new();

    internal bool ReadJump { get; private set; }
    internal bool ReadSprint { get; private set; }
    private bool ReadEntry { get; set; }
    internal bool SprintHeld { get; private set; }
    internal bool Airborne => air.Exists(w => w.Active);
    internal bool AwaitingAttack => dive.Exists(w => w.Next.Waiting == Watch.Attack);
    internal bool OnEntry => entry.Exists(w => w.Active);
    internal bool Enabled => ReadJump || ReadSprint || ReadEntry || Ledge.Enabled || Neutral.Enabled || Vault.Enabled;

    internal Watch Waiting => Requested(air) | Requested(dive) | Requested(entry);

    private static Watch Requested(List<JumpWindow> windows) {
        var requested = Watch.None;
        foreach (var window in windows) requested |= window.Entering ? Watch.Dash : window.Next.Waiting;
        return requested;
    }

    internal event Action? Configuring;
    internal event Action<Tick, ActionSample, bool>? Jumped;
    internal event Action<Tick, ButtonState, ActionSample>? SprintJumped;
    internal event Action<bool, bool>? Entered;
    internal event Action<ButtonState>? SprintSampled;
    internal event Action<Tick, bool, bool>? Downspiked;
    internal event Action<DashObservation, bool, bool>? Dashed;
    internal event Action<Tick>? Landed;
    internal event Action<Tick, bool, bool>? AirborneUpdated;
    internal event Action<Tick, bool, bool, bool, bool>? EntryUpdated;

    internal JumpWindow AfterJump(TechniqueState move) => Add(air, move);
    internal JumpWindow AfterSprint(TechniqueState move) => Add(dive, move);
    internal JumpWindow AfterEntry(TechniqueState move) => Add(entry, move);

    private static JumpWindow Add(List<JumpWindow> windows, TechniqueState move) {
        var window = new JumpWindow(move);
        windows.Add(window);
        return window;
    }

    private static bool Configure(List<JumpWindow> windows) {
        bool enabled = false;
        foreach (var window in windows) {
            if (window.Enabled) enabled = true;
            else window.Reset();
        }
        return enabled;
    }

    internal void Configure() {
        ReadJump = Configure(air);
        ReadSprint = Configure(dive);
        ReadEntry = Configure(entry);
        Ledge.Enabled = Vault.Enabled = false;
        Configuring?.Invoke();
        if (!Ledge.Enabled) Ledge.Reset();
        if (!Neutral.Enabled) Neutral.Reset();
    }

    internal void Jump(Tick now, ActionSample dash, bool pressed) {
        ResetJump();
        Jumped?.Invoke(now, dash, pressed);
    }

    internal void SprintJump(Tick now, ButtonState dash, ActionSample attack) {
        ResetJump();
        SprintHeld = dash.Held;
        SprintJumped?.Invoke(now, dash, attack);
    }

    internal void Enter(bool sprinting, bool dashing) => Entered?.Invoke(sprinting, dashing);

    // Doorway loading time does not consume the player's window.
    private void OpenEntry(Tick now) {
        foreach (var window in entry) {
            if (!window.Entering) continue;
            window.Entering = false;
            window.Next.Begin(QueuedAction.Dash, now, timeoutMs: 1500);
        }
    }

    internal void SampleSprint(Tick now, ButtonState sprint) {
        if (sprint.Released || entry.Exists(w => w.Entering)) SprintSampled?.Invoke(sprint);
        OpenEntry(now);
    }

    internal void Observe(in ActionObservation observation, bool held) {
        if (observation.Action == QueuedAction.Dash) {
            OpenEntry(observation.Time);
            foreach (var window in air) window.Next.Observe(observation);
            foreach (var window in entry) window.Next.Observe(observation);
        }
        else if (observation.Action == QueuedAction.Attack && AwaitingAttack && observation.Sample is { Requested: true })
            SprintHeld = held;
        foreach (var window in dive) window.Next.Observe(observation);
    }

    internal void Downspike(Tick now, bool held, bool queued) => Downspiked?.Invoke(now, held, queued);

    internal void OnDash(in DashObservation action, bool claimed, bool dashing) {
        OpenEntry(action.Time);
        Dashed?.Invoke(action, claimed, dashing && action.Grounded && !action.AirDash);
    }

    internal void Land(Tick now) => Landed?.Invoke(now);

    internal void Settle(Tick now, bool grounded, bool sprinting, bool spiking) {
        if (!Airborne && !dive.Exists(w => w.Active)) return;
        if (grounded) Land(now);
        AirborneUpdated?.Invoke(now, sprinting, spiking);
    }

    internal void ObserveEntry(Tick now, bool grounded, bool dashing, bool sprinting, bool interrupted) =>
        EntryUpdated?.Invoke(now, grounded, dashing, sprinting, interrupted);

    internal void InterruptJump() {
        foreach (var window in air) window.Reset();
    }

    internal void ResetJump() {
        InterruptJump();
        foreach (var window in dive) window.Reset();
    }

    internal void Reset() {
        ResetJump();
        foreach (var window in entry) window.Reset();
        Ledge.Reset();
        Neutral.Reset();
    }
}
