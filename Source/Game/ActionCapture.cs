using System.Diagnostics.CodeAnalysis;
using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game;

// Native callbacks can be nested. Only the matching move, never a different action, consumes its fallback.
internal sealed class ActionCapture(PracticeSession session, PlayerInputs inputs, Settings settings) {
    internal CombatPractice Combat { get; } = new(session, inputs);
    internal MovementPractice Movement { get; } = new(session, inputs, settings);
    internal bool Running { get; private set; }
    private bool slashing, dashing, grounded;
    private int lastSwing, lastDash, lastDown, lastJump, lastSprint, lastLaunch;
    private int jumpRequest = -1, ledgeLaunch = -1;
    private bool waitingForControl;
    private HeroController? owner;

    internal void Configure() {
        Combat.Configure();
        Movement.Configure();
        var watch = session.WatchedInputs | Movement.Inputs;
        if (session.Progress.Selected is { UsesMovement: true }) watch |= Watch.Move;
        inputs.Configure(watch);
        Running = settings.Enabled.Value && (Combat.NeedsUpdate || Movement.NeedsUpdate);
        if (!Running) Reset();
    }

    internal void Reset() {
        inputs.Reset();
        Movement.Reset();
        Combat.Reset();
        session.Progress.Clear();
        owner = null;
        lastSwing = lastDash = lastDown = lastJump = lastSprint = lastLaunch = -1;
        jumpRequest = ledgeLaunch = -1;
        waitingForControl = grounded = slashing = dashing = false;
    }

    internal void Enter(HeroController hero) {
        Reset();
        // Side gates can finish loading several frames before the player gets control.
        owner = hero;
        waitingForControl = true;
        var now = Runtime.Now;
        session.Progress.BeginFrame(now, 0);
        Movement.OnRoomEntry(hero);
    }

    private void Attach(HeroController hero) {
        owner = hero;
        var state = hero.cState;
        grounded = state.onGround;
        slashing = state.attacking;
        dashing = state.airDashing || state.dashing;
    }

    internal bool Prepare([NotNullWhen(true)] HeroController? hero) {
        if (!Running || Time.timeScale <= 0 || hero && hero!.cState is { isPaused: true }) return false;
        if (!Runtime.Playable(hero)) {
            if (!waitingForControl && !ReferenceEquals(owner, null)) Reset();
            return false;
        }
        if (owner == hero) {
            if (!waitingForControl) return true;
            waitingForControl = false;
        }
        else if (!ReferenceEquals(owner, null)) Reset();
        Attach(hero);
        return true;
    }

    internal void BeforeHero(HeroController hero, Tick now) {
        inputs.Sample(hero);
        if (session.Progress.Selected != null) session.Progress.BeginFrame(now, inputs.Horizontal);
        if (Combat.NeedsUpdate) Combat.BeforeHero(hero, now);
        if (Combat.WatchesRecovery) ObserveEdges(hero, now);
        if (Movement.NeedsUpdate) Movement.BeforeHero(hero, now);
    }

    internal void AfterHero(HeroController hero, Tick now) {
        if (Combat.WatchesRecovery) ObserveEdges(hero, now);
        if (hero.cState.onGround) Landing(hero, now);
        else grounded = false;
        if (Combat.NeedsUpdate) Combat.AfterHero(hero, now);
        if (Movement.NeedsUpdate) Movement.AfterHero(hero, now, lastJump == now.Frame);
    }

    private void ObserveEdges(HeroController hero, Tick now) {
        var state = hero.cState;
        bool dash = state.dashing || state.airDashing;
        bool slash = state.attacking && !state.downAttacking && !state.downSpiking && !state.downSpikeAntic;
        if (!dashing && dash) Dash(hero, now, state.airDashing || !state.onGround, hero.attack_cooldown);
        if (!slashing && slash) SwingStarted(hero, now, Swing.Side);
        dashing = dash;
        slashing = slash;
    }

    internal void CheckQueues(HeroController hero, Tick now) {
        var requested = Movement.Waiting | Combat.Waiting;
        if ((requested & Watch.QuickCast) != 0) Combat.BeforeSkill(hero, now);
        if ((requested & (Watch.Dash | Watch.Attack)) == 0) return;
        bool allowed = GameBindings.AcceptsInput(hero);
        if ((requested & Watch.Dash) != 0) Check(QueuedAction.Dash);
        if ((requested & Watch.Attack) != 0) Check(QueuedAction.Attack);

        void Check(QueuedAction control) {
            Observe(hero, new(now, control, inputs.Check(hero, control, allowed)));
        }
    }

    internal void Observe(HeroController hero, in ActionObservation observation) {
        if (Combat.NeedsUpdate) Combat.Observe(observation);
        if (Movement.NeedsUpdate) Movement.Observe(hero, observation);
    }

    internal void BeginJump(HeroController hero) {
        int frame = Runtime.Frame;
        if (jumpRequest == frame) return;
        jumpRequest = frame;
        ledgeLaunch = hero.cState.onGround ? -1 : jumpRequest;
    }

    internal void LeftGround(HeroController hero) {
        grounded = false;
        var now = Runtime.Now;
        Movement.OnLeftGround(hero, now, jumpRequest == now.Frame);
    }

    internal void Jump(HeroController hero, bool sprint) {
        var now = Runtime.Now;
        bool jumping = jumpRequest == now.Frame;
        sprint |= hero.cState.shuttleCock;
        if (sprint ? lastSprint == now.Frame : lastJump == now.Frame) return;
        if ((jumping || sprint) && lastLaunch != now.Frame) {
            lastLaunch = now.Frame;
            if (Combat.NeedsUpdate) Combat.OnJump(now);
        }
        lastJump = now.Frame;
        if (sprint) lastSprint = now.Frame;
        if (jumping || sprint) Movement.OnJump(hero, now, sprint);
        else Movement.OnUnclassifiedJump(now);
        grounded = false;
        // Buffered sprint launches can run without the outer HeroJump call.
        if (sprint && !jumping) Movement.OnLaunch(hero, now, true, ledgeLaunch == now.Frame);
    }

    internal void EndJump(HeroController hero) {
        var now = Runtime.Now;
        if (jumpRequest != now.Frame) return;
        jumpRequest = -1;
        Movement.OnLaunch(hero, now, lastSprint == now.Frame, ledgeLaunch == now.Frame);
    }

    internal void Landing(HeroController hero, Tick now) {
        if (grounded || !hero.cState.onGround) return;
        grounded = true;
        Movement.OnLanding(hero, now);
        Combat.OnLanding(now);
    }

    internal void DownAttack(HeroController hero) {
        Movement.AfterDownAttack(hero);
        var state = hero.cState;
        var now = Runtime.Now;
        if (state.downAttacking || state.downSpikeAntic || state.downSpiking) Dive(hero, now);
    }

    private void Dive(HeroController hero, Tick now) {
        if (lastDown == now.Frame) return;
        lastDown = now.Frame;
        if (Movement.NeedsUpdate) Movement.OnDownAttack(hero, now);
        if (Combat.NeedsUpdate) Combat.OnDownAttack(now);
    }

    internal void Dash(HeroController hero, Tick now, bool airborne, float cooldown) {
        if (lastDash == now.Frame) return;
        lastDash = now.Frame;
        dashing = true;
        var state = hero.cState;
        var dash = new DashObservation(now, airborne, downward: hero.dashingDown, facingRight: state.facingRight,
            grounded: state.onGround, airDash: state.airDashing, cooldown: cooldown,
            attackQueued: GameBindings.Queued(hero, QueuedAction.Attack));
        bool claimed = Combat.NeedsUpdate && Combat.OnDash(hero, in dash);
        if (Movement.NeedsUpdate) Movement.OnDash(in dash, claimed, state.dashing);
    }

    internal void Cooldown(HeroController hero, bool airborne, float before) {
        if (!airborne || before <= 0 || hero.attack_cooldown >= before) return;
        Movement.InterruptJumpDash();
        Combat.OnCooldownReset(Runtime.Now, before);
    }

    internal void OnSlash(HeroController hero, NailAttackBase slash) {
        var now = Runtime.Now;
        if (lastSwing == now.Frame) return;
        if (slash == hero.normalSlash || slash == hero.alternateSlash || slash == hero.wallSlash)
            SwingStarted(hero, now, Swing.Side);
        else if (slash == hero.upSlash || slash == hero.altUpSlash) SwingStarted(hero, now, Swing.Up);
        else if (slash == hero.downSlash || slash == hero.altDownSlash) SwingStarted(hero, now, Swing.Down);
    }

    internal void SwingStarted(HeroController hero, Tick now, Swing direction) {
        if (lastSwing == now.Frame) return;
        lastSwing = now.Frame;
        if (direction == Swing.Down) {
            Dive(hero, now);
            return;
        }
        slashing = true;
        var attack = new AttackObservation(now, direction, !hero.cState.onGround, hero.cState.facingRight, hero.attack_cooldown);
        if (Combat.NeedsUpdate) Combat.OnAttack(in attack);
        Movement.InterruptJumpDash();
    }

    internal void Cleared(bool all) {
        if (inputs.Cleared(Control.Jump)) Movement.OnJumpCleared();
        if (!all) return;
        inputs.Cleared(Control.Dash);
        inputs.Cleared(Control.Attack);
        inputs.Cleared(Control.QuickCast);
    }
}
