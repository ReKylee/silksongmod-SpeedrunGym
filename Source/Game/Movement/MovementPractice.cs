using HutongGames.PlayMaker;
using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game;

internal sealed class MovementPractice {
    private readonly PlayerInputs inputs;
    private readonly Settings settings;
    private readonly JumpActions jumps;
    private readonly LedgeGrace ledge;
    private readonly ThrustLanding landing;
    private readonly SprintTiming sprint;
    private readonly WallTiming wall;
    private readonly WallReader walls;
    private readonly FlightReader flight;
    private readonly VaultReader vault;
    private bool watchStep, watchHeight;
    private bool neutralAttack, executingQueue;

    internal MovementPractice(PracticeSession session, PlayerInputs inputs, Settings settings) {
        this.inputs = inputs;
        this.settings = settings;
        jumps = session.Jumps;
        ledge = jumps.Ledge;
        landing = jumps.Neutral;
        sprint = session.Sprints;
        sprint.HeightNotice += extra => session.Notice("Jump height", $"{extra:+0.000;-0.000;0.000} units vs regular jump");
        wall = session.Walls;
        walls = new(inputs, wall);
        flight = new(settings, landing, sprint, wall);
        vault = new(jumps.Vault);
    }

    internal Watch Inputs => watchHeight ? flight.Inputs : Watch.None;
    internal Watch Waiting => jumps.Waiting;
    internal bool NeedsUpdate { get; private set; }
    internal RulerSnapshot Ruler => flight.Ruler;

    internal void Configure() {
        jumps.Configure();
        wall.Configure();
        sprint.Configure();
        watchHeight = settings.Enabled.Value && flight.Enabled;
        watchStep = watchHeight && flight.StepEnabled;
        if (!watchHeight) flight.Reset();
        if (!watchStep) sprint.Reset();
        if (!vault.Enabled) vault.Reset();
        if (!landing.Enabled) neutralAttack = false;
        NeedsUpdate = settings.Enabled.Value && (jumps.Enabled || wall.Enabled || watchHeight);
    }

    internal void BeforeHero(HeroController hero, Tick now) {
        var jump = inputs[Control.Jump];
        var s = hero.cState;
        if (ledge.Enabled) {
            ledge.ObserveFloor(now, s.onGround, Jumping(hero));
            ledge.ObserveInput(now, jump.Edge, s.dashing || s.isSprinting, hero.ledgeBufferSteps);
        }
        var dash = inputs[Control.Dash];
        if (jumps.OnEntry || dash.Released) jumps.SampleSprint(now, dash);
        if (watchStep) sprint.Observe(now, dash.Edge, jump.Edge, s.onGround && s.dashing && !s.airDashing);
        if (watchHeight) flight.ObserveInput(hero, jump);
        if (wall.Enabled) walls.BeforeHero(hero, now);
        if (landing.Active && !landing.TakingOff) {
            landing.Observe(now, hero.downSpikeTimer, inputs.Horizontal == 0, GameBindings.Queued(hero, QueuedAction.Jump));
            CheckJump(hero);
        }
    }

    internal void AfterHero(HeroController hero, Tick now, bool jumped) {
        var s = hero.cState;
        jumps.Settle(now, s.onGround, s.isSprinting, s.downSpikeAntic || s.downSpiking);
        if (jumps.OnEntry) jumps.ObserveEntry(now, s.onGround, s.dashing, s.isSprinting && inputs[Control.Dash].Held,
            s.jumping || s.airDashing || s.attacking || s.isToolThrowing);
        if (ledge.Enabled) {
            ledge.Settle(now, jumped || s.onGround || s.wallJumping || s.wallSliding || s.downSpikeBouncing,
                s.doubleJumping || s.floating, hero.ledgeBufferSteps > 0,
                hero.queuedWallJumpInterrupt || s.dashing || s.isSprinting);
            ledge.ObserveFloor(now, s.onGround, Jumping(hero));
        }
        if (landing.Active) {
            if (s.onGround && landing.Diving) LandPogo(hero, now);
            landing.Settle(now, s.dashing || s.downSpikeBouncing);
        }
        if (watchHeight) flight.Settle(hero, now, inputs[Control.Jump].Held);
        if (wall.NeedsContact) walls.AfterHero(hero, now);
        if (vault.Enabled) vault.Settle(hero);
    }

    private static bool Jumping(HeroController hero) => hero.cState.jumping || hero.cState.wallJumping
        || hero.cState.doubleJumping || hero.cState.downSpikeBouncing;

    internal void Observe(HeroController hero, in ActionObservation observation) {
        if (observation.Action == QueuedAction.Attack && jumps.AwaitingAttack && observation.Sample is { } sample) {
            bool down = GameBindings.LogicalHeld(hero, Control.Down);
            bool possible = sample.Available && !hero.cState.onGround && (down || hero.CanDownAttack());
            jumps.Observe(new(observation.Time, QueuedAction.Attack, sample.Qualify(possible, down)), inputs[Control.Dash].Held);
            return;
        }
        jumps.Observe(observation, false);
    }

    internal void InterruptJumpDash() => jumps.InterruptJump();
    internal void OnDash(in DashObservation action, bool claimed, bool dashing) {
        jumps.OnDash(action, claimed, dashing);
        if (!dashing || !action.Grounded || action.AirDash) return;
        if (ledge.Enabled) ledge.GroundDash();
        if (watchStep) sprint.GroundDash();
    }

    internal void OnUnclassifiedJump(Tick now) {
        jumps.ResetJump();
        landing.Launch(now);
    }

    internal void OnJump(HeroController hero, Tick now, bool sprint) {
        if (ledge.Enabled) ledge.Launch(now);
        if (landing.Enabled) landing.Launch(now, canPogo: !sprint);
        if (sprint && jumps.ReadSprint && IsSpike(hero)) {
            bool down = GameBindings.LogicalHeld(hero, Control.Down);
            var opener = new ActionSample(false, down && GameBindings.Queued(hero, QueuedAction.Attack),
                down && inputs[Control.Attack].Pressed);
            jumps.SprintJump(now, inputs[Control.Dash], opener);
        }
        else if (!sprint && jumps.ReadJump) {
            jumps.Jump(now, inputs.Check(hero, QueuedAction.Dash, GameBindings.AcceptsInput(hero)), inputs[Control.Jump].Pressed);
        }
        else jumps.ResetJump();
    }

    internal void OnLaunch(HeroController hero, Tick now, bool sprint, bool fromLedge) {
        if (watchHeight) flight.Launch(hero, now, sprint, fromLedge, inputs[Control.Jump].Held);
    }

    internal void OnLeftGround(HeroController hero, Tick now, bool jumpRequested) {
        if (!ledge.Enabled || hero.cState.onGround) return;
        ledge.ObserveFloor(now, false, Jumping(hero), jumpRequested);
        ledge.ObserveInput(now, Edge.None, false, hero.ledgeBufferSteps);
    }

    internal void OnLanding(HeroController hero, Tick now) {
        jumps.Land(now);
        if (ledge.Enabled) ledge.ObserveFloor(now, true, false);
        if (watchHeight) flight.Grounded(hero);
        if (landing.TakingOff) landing.Reset();
        if (landing.Diving) LandPogo(hero, now);
    }

    internal void OnRoomEntry(HeroController hero) => jumps.Enter(hero.exitedSprinting, hero.cState.dashing);

    internal bool NeedsState(string state) =>
        jumps.Airborne && state == "Take Control" ||
        vault.Enabled && (state == "Dashed" || vault.Dashing) ||
        watchStep && (state == "Jump Antic" || sprint.Anticipating);

    internal void OnState(HeroController hero, Fsm fsm, FsmState state, Tick now) {
        if (state.Name == "Take Control" && fsm == hero.harpoonDashFSM?.Fsm) jumps.InterruptJump();
        if ((!vault.Enabled && !watchStep) || !hero.sprintFSM || fsm != hero.sprintFSM.Fsm) return;
        if (vault.Enabled) vault.Enter(hero, state.Name);
        if (!watchStep) return;
        if (state.Name == "Jump Antic") sprint.Begin(now);
        else sprint.ExitDip(now, state.Name == "Jump");
    }

    internal void OnBump(HeroController hero, bool hit) {
        if (vault.Enabled) vault.Bump(hero, hit);
    }

    internal void OnCollision(HeroController hero, Collision2D collision) {
        if (watchHeight) flight.Collision(hero, collision);
    }

    internal void OnJumpCleared() {
        wall.ClearInput();
        sprint.InputCleared();
        flight.ClearInput();
    }

    internal void OnWallQueue(Tick now) {
        if (wall.ReadReach) wall.Queued(now);
    }

    internal void ExecutingQueue(bool active) => executingQueue = active;

    internal void OnWallJump(HeroController hero, Tick now) {
        jumps.ResetJump();
        if (landing.Active) landing.Reset();
        if (watchHeight) flight.Interrupt(hero);
        if (watchStep) sprint.Reset();
        bool timed = wall.Enabled && wall.Launch(now, executingQueue);
        if (watchHeight) flight.WallLaunch(hero, now, timed);
    }

    private static bool IsSpike(HeroController hero) =>
        hero.Config.DownSlashType == HeroControllerConfig.DownSlashTypes.DownSpike;

    internal void BeforeDownAttack(HeroController hero) {
        neutralAttack = landing.Enabled && IsSpike(hero) && !hero.cState.shuttleCock;
    }

    internal void AfterDownAttack(HeroController hero) {
        if (!hero.cState.downSpikeAntic && !hero.cState.downSpiking) neutralAttack = false;
    }

    internal void OnDownAttack(HeroController hero, Tick now) {
        jumps.InterruptJump();
        if (jumps.AwaitingAttack && IsSpike(hero))
            jumps.Downspike(now, inputs[Control.Dash].Held, GameBindings.Queued(hero, QueuedAction.Dash));
    }

    internal void OnThrust(HeroController hero, Tick now) {
        if (!hero.cState.downSpiking) return;
        if (watchHeight) flight.ThrustStarted(hero);
        if (!neutralAttack) return;
        neutralAttack = false;
        landing.Begin(now, PhysicsContext.Thrust(hero), hero.downSpikeTimer, inputs.Horizontal == 0);
    }

    internal void EndThrust(HeroController hero, Tick now) {
        if (watchHeight) flight.ThrustEnded();
        landing.EndThrust(now, hero.downSpikeTimer);
        neutralAttack = false;
    }

    internal void LandPogo(HeroController hero, Tick now, bool? idle = null) {
        if (!landing.CanLand) return;
        landing.Land(now, hero.downSpikeTimer, GameBindings.Queued(hero, QueuedAction.Jump), idle);
        CheckJump(hero);
    }

    private void CheckJump(HeroController hero) {
        // The CanJump postfix reads the result. Calling it in the air would consume ledge grace.
        if (landing.Waiting && hero.cState.onGround) hero.CanJump();
    }

    internal void OnJumpEligibility(Tick now, bool available) => landing.ObserveJump(now, available);
    internal void ClearComparisons() => flight.ClearComparisons();

    internal void Reset() {
        executingQueue = neutralAttack = false;
        jumps.Reset();
        sprint.Reset();
        flight.Reset();
        wall.Reset();
        vault.Reset();
    }
}
