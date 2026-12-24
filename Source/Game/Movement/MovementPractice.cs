using HutongGames.PlayMaker;
using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Game;

internal sealed class MovementPractice {
    private readonly PracticeSession session;
    private readonly PlayerInputs inputs;
    private readonly Settings settings;
    private readonly DashPractice dash;
    private readonly LedgeJump ledge;
    private readonly NeutralLanding landing;
    private readonly SprintJump sprint;
    private readonly WallTiming wall;
    private readonly WallReader walls;
    private readonly FlightReader flight;
    private readonly VaultReader vault;
    private bool watchLedge, watchLanding, watchWalls, watchStep, watchVault, watchHeight;
    private bool neutralAttack, executingQueue;

    internal MovementPractice(PracticeSession session, PlayerInputs inputs, Settings settings) {
        this.session = session;
        this.inputs = inputs;
        this.settings = settings;
        dash = new(session);
        ledge = new(session);
        landing = new(session);
        sprint = new(session);
        wall = new(session);
        walls = new(session, inputs, wall);
        flight = new(session, settings, sprint, wall);
        vault = new(session);
    }

    internal Watch Inputs { get; private set; }
    internal Watch Waiting => dash.Waiting;
    internal bool NeedsUpdate { get; private set; }
    internal RulerSnapshot Ruler => flight.Ruler;

    internal void Configure() {
        dash.Configure();
        watchLedge = session.Options.Watches(Technique.CoyoteJump);
        watchLanding = session.Options.Watches(Technique.NeutralPogo);
        watchWalls = session.Options.Watches(Technique.WallJump) || session.Options.Watches(Technique.WallCling)
            || session.Options.Watches(Technique.JumpRepress);
        watchStep = flight.StepEnabled;
        watchVault = session.Options.Watches(Technique.Vault);
        watchHeight = settings.Enabled.Value && (flight.Enabled || watchWalls);
        if (!watchWalls) wall.Reset();
        if (!watchLedge) ledge.Reset();
        if (!watchHeight) flight.Reset();
        if (!watchStep) sprint.Reset();
        if (!watchVault) vault.Reset();
        if (!watchLanding) {
            landing.Reset();
            neutralAttack = false;
        }

        Inputs = Watch.None;
        if (watchLedge || watchWalls || watchHeight && flight.NeedsJump) Inputs |= Watch.Jump;
        if (watchStep || session.Options.Watches(Technique.TransitionDash)) Inputs |= Watch.Dash;
        if (watchLanding || session.Options.Watches(Technique.WallJump) || session.Options.Watches(Technique.WallCling)) Inputs |= Watch.Move;
        if (session.Options.Watches(Technique.JumpDash)) Inputs |= Watch.Jump | Watch.Dash;
        if (session.Options.Watches(Technique.PogoDash)) Inputs |= Watch.Dash | Watch.Attack;
        NeedsUpdate = settings.Enabled.Value && (Inputs != Watch.None || watchHeight || watchVault);
        if (!NeedsUpdate) Inputs = Watch.None;
    }

    internal void BeforeHero(HeroController hero, Tick now) {
        var jump = inputs[Control.Jump];
        var s = hero.cState;
        if (watchLedge) {
            ledge.ObserveFloor(now, s.onGround, Jumping(hero));
            ledge.ObserveInput(now, jump.Edge, s.dashing || s.isSprinting, hero.ledgeBufferSteps);
        }
        if (inputs[Control.Dash].Released) dash.ObserveRelease();
        if (watchStep) sprint.Observe(now, inputs[Control.Dash].Edge, jump.Edge, s.onGround && s.dashing && !s.airDashing);
        if (watchHeight) flight.ObserveInput(hero, jump);
        if (watchWalls) walls.BeforeHero(hero, now);
        if (landing.Active && !landing.TakingOff) {
            landing.Observe(now, hero.downSpikeTimer, inputs.Horizontal == 0, GameBindings.Queued(hero, Control.Jump));
            CheckJump(hero);
        }
    }

    internal void AfterHero(HeroController hero, Tick now, bool jumped) {
        var s = hero.cState;
        dash.FinishFrame(now, s.onGround, s.isSprinting, s.downSpikeAntic || s.downSpiking);
        if (dash.OnEntry) dash.ObserveEntry(now, s.onGround, s.dashing, s.isSprinting && inputs[Control.Dash].Held,
            s.jumping || s.airDashing || s.attacking || s.isToolThrowing);
        if (watchLedge) {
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
        if (watchWalls) walls.AfterHero(hero, now);
        if (watchVault) vault.Settle(hero);
    }

    private static bool Jumping(HeroController hero) => hero.cState.jumping || hero.cState.wallJumping
        || hero.cState.doubleJumping || hero.cState.downSpikeBouncing;

    internal void Observe(HeroController hero, in ActionObservation observation) {
        if (observation.Control == Control.Attack && dash.AwaitingAttack && observation.Sample is { } sample) {
            bool down = GameBindings.LogicalHeld(hero, Control.Down);
            bool possible = sample.Available && !hero.cState.onGround && (down || hero.CanDownAttack());
            dash.Observe(new(observation.Time, Control.Attack, sample.Qualify(possible, down)), inputs[Control.Dash].Held);
            return;
        }
        dash.Observe(observation, false);
    }

    internal void InterruptJumpDash() => dash.InterruptJump();
    internal void OnDash(in DashObservation action, bool claimed, bool dashing) {
        dash.OnDash(action, claimed, dashing);
        if (!dashing || !action.Grounded || action.AirDash) return;
        if (watchLedge) ledge.GroundDash();
        if (watchStep) sprint.GroundDash();
    }

    internal void OnUnclassifiedJump(Tick now) {
        dash.ResetJump();
        landing.Launch(now);
    }

    internal void OnJump(HeroController hero, Tick now, bool sprint) {
        if (watchLedge) ledge.Launch(now);
        if (watchLanding) landing.Launch(now, canPogo: !sprint);
        if (sprint && session.Options.Watches(Technique.PogoDash) && IsSpike(hero)) {
            bool down = GameBindings.LogicalHeld(hero, Control.Down);
            var opener = new ActionSample(false, down && GameBindings.Queued(hero, Control.Attack),
                down && inputs[Control.Attack].Pressed);
            dash.SprintLaunch(now, inputs[Control.Dash], opener);
        }
        else if (!sprint && session.Options.Watches(Technique.JumpDash))
            dash.Launch(now, inputs.Check(hero, Control.Dash, GameBindings.AcceptsInput(hero)), inputs[Control.Jump].Pressed);
        else dash.ResetJump();
    }

    internal void OnLaunch(HeroController hero, Tick now, bool sprint, bool fromLedge) {
        if (watchHeight) flight.Launch(hero, now, sprint, fromLedge, inputs[Control.Jump].Held);
    }

    internal void OnLeftGround(HeroController hero, Tick now, bool jumpRequested) {
        if (!watchLedge || hero.cState.onGround) return;
        ledge.ObserveFloor(now, false, Jumping(hero), jumpRequested);
        ledge.ObserveInput(now, Edge.None, false, hero.ledgeBufferSteps);
    }

    internal void OnLanding(HeroController hero, Tick now) {
        dash.OnLanding(now);
        if (watchLedge) ledge.ObserveFloor(now, true, false);
        if (watchHeight) flight.Grounded(hero);
        if (landing.TakingOff) landing.Reset();
        if (landing.Diving) LandPogo(hero, now);
    }

    internal void OnRoomEntry(HeroController hero, Tick now) {
        if (session.Options.Watches(Technique.TransitionDash)) dash.Enter(now, hero.exitedSprinting, hero.cState.dashing);
    }

    internal bool NeedsState(string state) =>
        dash.Jumping && state == "Take Control" ||
        watchVault && (state == "Dashed" || vault.Dashing) ||
        watchStep && (state == "Jump Antic" || sprint.Anticipating);

    internal void OnState(HeroController hero, Fsm fsm, FsmState state, Tick now) {
        if (state.Name == "Take Control" && fsm == hero.harpoonDashFSM?.Fsm) dash.InterruptJump();
        if ((!watchVault && !watchStep) || !hero.sprintFSM || fsm != hero.sprintFSM.Fsm) return;
        if (watchVault) vault.Enter(hero, state.Name);
        if (!watchStep) return;
        if (state.Name == "Jump Antic") sprint.Begin(now);
        else sprint.ExitDip(now, state.Name == "Jump");
    }

    internal void OnBump(HeroController hero, bool hit) {
        if (watchVault) vault.Bump(hero, hit);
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
        if (session.Options.Watches(Technique.WallJump)) wall.Queued(now);
    }

    internal void ExecutingQueue(bool active) => executingQueue = active;

    internal void OnWallJump(HeroController hero, Tick now) {
        dash.ResetJump();
        if (landing.Active) landing.Reset();
        if (!watchHeight) return;
        flight.Interrupt(hero);
        sprint.Reset();
        bool repressed = wall.HasRepress && session.Options.Tracks(Technique.JumpRepress);
        if (watchWalls) wall.Launch(now, executingQueue);
        flight.WallLaunch(hero, now, wall.Measuring || repressed);
    }

    private static bool IsSpike(HeroController hero) =>
        hero.Config.DownSlashType == HeroControllerConfig.DownSlashTypes.DownSpike;

    internal void BeforeDownAttack(HeroController hero) {
        neutralAttack = watchLanding && IsSpike(hero) && !hero.cState.shuttleCock;
    }

    internal void AfterDownAttack(HeroController hero) {
        if (!hero.cState.downSpikeAntic && !hero.cState.downSpiking) neutralAttack = false;
    }

    internal void OnDownAttack(HeroController hero, Tick now) {
        dash.InterruptJump();
        if (dash.AwaitingAttack && IsSpike(hero))
            dash.Downspike(now, inputs[Control.Dash].Held, GameBindings.Queued(hero, Control.Dash));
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
        if (!landing.Diving) return;
        landing.Land(now, hero.downSpikeTimer, GameBindings.Queued(hero, Control.Jump), idle);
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
        dash.Reset();
        ledge.Reset();
        landing.Reset();
        sprint.Reset();
        flight.Reset();
        wall.Reset();
        vault.Reset();
    }
}
