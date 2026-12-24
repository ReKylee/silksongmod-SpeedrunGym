using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Game;

// Native launch and collision callbacks give the vertical sample a physical start and stop.
internal sealed class FlightReader(PracticeSession session, Settings settings, SprintJump sprint, WallTiming wall) {
    private enum Flight { None, Ground, Sprint, Wall }
    private enum Dive { None, Ready, Thrust, Falling }

    private readonly Terrain terrain = new();
    private readonly JumpRuler ruler = new();
    private PhysicsContext? context;
    private HeroControllerConfig? crest;
    private ThrustProfile thrust;
    private Terrain.Floor? floor;
    private Flight flight;
    private Dive dive;
    private JumpRise rise;
    private Tick launch;
    private bool relaunch, peaked;
    private float? groundPeak, sprintPeak, wallPeak, pogoHeight;

    internal bool StepEnabled => settings.StepHeight.Value != StepJumpMode.Off ||
        session.Options.Watches(Technique.StepJump) || session.Options.Watches(Technique.LazymanJump);
    private bool SprintEnabled => settings.SprintGuide.Value || session.Options.Watches(Technique.SprintJump);
    private bool GroundEnabled => settings.GroundGuide.Value || settings.PogoGuide.Value;
    private bool AllWalls => settings.WallHeight.Value is WallHeightMode.EveryWallJump or WallHeightMode.LinesOnly;
    internal bool Enabled => GroundEnabled || SprintEnabled || StepEnabled || AllWalls || settings.AlwaysShowLines.Value;
    internal bool NeedsJump => StepEnabled || SprintEnabled ||
        settings.ShowCloak.Value && (GroundEnabled || settings.WallHeight.Value == WallHeightMode.EveryWallJump);
    internal RulerSnapshot Ruler => ruler.Read(settings.Enabled.Value && settings.AlwaysShowLines.Value, settings.ShowPrevious.Value);

    internal void ObserveInput(HeroController hero, ButtonState jump) {
        if (flight == Flight.Sprint && !jump.Held) rise.Release();
        if (ruler.Active && settings.ShowCloak.Value && jump.Edge != Edge.None)
            ruler.Press(jump.Pressed && !hero.cState.onGround && hero.playerData.hasBrolly ? Feet(hero) : null);
    }

    internal void ClearInput() {
        rise.Release();
        ruler.Press(null);
    }

    private static float Feet(HeroController hero) => hero.col2d.bounds.min.y;

    private void Begin(HeroController hero, Tick now, Flight kind, bool held) {
        if (context is not { } active || !active.Matches(hero)) {
            ClearComparisons();
            context = new PhysicsContext(hero);
        }
        flight = kind;
        launch = now;
        rise = new JumpRise(hero.rb2d.position.y, held);
        peaked = relaunch = false;
    }

    internal void Launch(HeroController hero, Tick now, bool sprinting, bool fromLedge, bool held) {
        if (hero.cState.wallJumping || hero.cState.doubleJumping) return;
        if (flight == Flight.Sprint && sprint.Rejump) return;
        if (!sprinting && flight == Flight.Ground && relaunch && !peaked && dive is Dive.None or Dive.Ready) {
            relaunch = false;
            ruler.Press(null);
            return;
        }
        Interrupt(hero);
        if (sprinting && fromLedge) {
            sprint.Reset();
            ruler.Hide();
            return;
        }
        if (sprinting) SprintLaunch(hero, now, held);
        else if (GroundEnabled) GroundLaunch(hero, now);
    }

    private void SprintLaunch(HeroController hero, Tick now, bool held) {
        if (!SprintEnabled && !sprint.Tracking) {
            if (settings.GroundGuide.Value)
                ruler.Begin(Feet(hero), hero.cState.facingRight, settings.Side.Value, null, null);
            return;
        }
        Begin(hero, now, Flight.Sprint, held);
        sprint.Launch(now, held);
        if (SprintEnabled && PhysicsContext.CanMeasure(hero, false)) floor = terrain.FlatFloor(hero);
        if (settings.SprintGuide.Value || settings.GroundGuide.Value) {
            bool target = settings.SprintGuide.Value && floor.HasValue;
            ruler.Begin(Feet(hero), hero.cState.facingRight, settings.Side.Value,
                target ? HeightReference.Full : null, target ? sprintPeak : null);
        }
        if (!floor.HasValue && !sprint.Tracking) Stop();
    }

    private void GroundLaunch(HeroController hero, Tick now) {
        Begin(hero, now, Flight.Ground, false);
        bool supported = PhysicsContext.CanMeasure(hero, false);
        if (supported && settings.PogoGuide.Value && TryPogo(hero)) return;
        bool measure = supported && settings.GroundGuide.Value;
        ruler.Begin(Feet(hero), hero.cState.facingRight, settings.Side.Value,
            measure ? HeightReference.Full : null, measure ? groundPeak : null);
        if (!measure) Stop();
    }

    private bool TryPogo(HeroController hero) {
        var config = hero.Config;
        if (hero.cState.shuttleCock || !config.DownspikeThrusts
            || config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike
            || terrain.FlatFloor(hero) is not { } surface) return false;
        var current = PhysicsContext.Thrust(hero);
        if (session.Options.TimingFor(Technique.NeutralPogo).LandingMs is not { } margin
            || current.Target(margin) is not { } target) return false;
        if (!SameThrust(hero)) pogoHeight = null;
        crest = config;
        thrust = current;
        floor = surface;
        dive = Dive.Ready;
        ruler.Begin(surface.Y, hero.cState.facingRight, settings.Side.Value, target, pogoHeight, RulerMode.Pogo);
        return true;
    }

    private bool SameThrust(HeroController hero) => crest == hero.Config && !hero.cState.shuttleCock
        && hero.Config.DownspikeThrusts && hero.Config.DownspikeSpeed == thrust.Speed
        && hero.Config.DownSpikeTime == thrust.Duration && Time.fixedDeltaTime == thrust.Tick;

    internal void ThrustStarted(HeroController hero) {
        if (dive != Dive.Ready || floor is not { } surface) return;
        float height = Feet(hero) - surface.Y;
        if (!SameThrust(hero) || !PhysicsContext.CanMeasure(hero, false) || height <= 0 || !float.IsFinite(height)
            || !terrain.SameFloor(hero, surface, Mathf.Max(.5f, height + .2f))) {
            Stop();
            return;
        }
        dive = Dive.Thrust;
        ruler.Peak = height;
    }

    internal void ThrustEnded() {
        if (dive == Dive.Thrust) dive = Dive.Falling;
    }

    internal void WallLaunch(HeroController hero, Tick now, bool timed) {
        var mode = settings.WallHeight.Value;
        bool meter = mode == WallHeightMode.EveryWallJump || mode == WallHeightMode.WithTiming && timed;
        if (meter || mode == WallHeightMode.LinesOnly || ruler.Active)
            ruler.Begin(Feet(hero), hero.cState.facingRight, settings.Side.Value,
                meter ? HeightReference.Wall : null, meter ? wallPeak : null, meter ? RulerMode.Wall : RulerMode.LinesOnly);
        if (meter || wall.Measuring) Begin(hero, now, Flight.Wall, false);
    }

    internal void Grounded(HeroController hero) {
        if (dive is Dive.Thrust or Dive.Falling && floor is { } surface && SameThrust(hero)
            && PhysicsContext.CanMeasure(hero, false) && terrain.SameFloor(hero, surface, .3f)) pogoHeight = ruler.Peak;
        Interrupt(hero);
        ruler.Hide();
    }

    internal void Settle(HeroController hero, Tick now, bool held) {
        var state = hero.cState;
        if (state.onGround && (flight != Flight.None || ruler.Active)) Grounded(hero);
        if (ruler.Active) ruler.Observe(state.downSpikeAntic || state.downSpiking || state.downSpikeRecovery,
            state.floating, state.doubleJumping);
        else if (settings.AlwaysShowLines.Value) ruler.Orient(state.facingRight, settings.Side.Value);
        if (flight == Flight.None) return;
        if (context is not { } active || !active.Matches(hero)) {
            Stop();
            ClearComparisons();
            return;
        }
        if (!now.Within(launch, 1500) || !PhysicsContext.CanMeasure(hero, flight == Flight.Wall) || floor is { Stable: false }) {
            Interrupt(hero);
            return;
        }
        if (dive != Dive.None) {
            if (!SameThrust(hero) || dive == Dive.Thrust && !state.downSpiking && !state.downSpikeAntic && !state.downSpikeRecovery) {
                Stop();
                return;
            }
            if (dive != Dive.Ready || state.downSpikeAntic) return;
        }
        if (state.wallScrambling || state.downSpiking || state.attacking && !state.downSpikeAntic) {
            Interrupt(hero);
            return;
        }
        if (peaked) return;
        rise.Sample(hero.rb2d.position.y);
        bool ascending = hero.rb2d.linearVelocity.y > 0;
        relaunch = !state.jumping && ascending;
        if (rise.Height <= 0 || ascending || state.jumping || state.downSpikeAntic) return;
        if (flight == Flight.Ground && hero.ledgeBufferSteps > 0) return;
        Peak(held);
    }

    private void Peak(bool held) {
        peaked = true;
        if (flight == Flight.Wall) {
            Stop(rise.Height);
            return;
        }
        if (flight == Flight.Sprint) {
            if (floor.HasValue) sprintPeak = rise.Height;
            sprint.Complete(rise, floor.HasValue, held, settings.StepHeight.Value);
        }
        else if (settings.GroundGuide.Value) groundPeak = rise.Height;
        if (dive == Dive.None) {
            if (ruler.Active) ruler.Peak = rise.Height;
            DiscardFlight();
        }
    }

    internal void Collision(HeroController hero, Collision2D collision) {
        if (flight == Flight.None) return;
        for (int i = 0; i < collision.contactCount; i++) {
            float normal = collision.GetContact(i).normal.y;
            if (flight == Flight.Wall ? Mathf.Abs(normal) <= .005f : normal >= .995f) continue;
            Interrupt(hero);
            break;
        }
    }

    internal void Interrupt(HeroController hero) {
        if (flight == Flight.None) return;
        if (flight == Flight.Wall && context is { } active && active.Matches(hero)) {
            rise.Sample(hero.rb2d.position.y);
            Stop(rise.Height);
        }
        else Stop();
    }

    private void Stop(float? height = null) {
        if (flight == Flight.Wall) {
            if (height is > 0 && ruler.WallMeter) wallPeak = ruler.Peak = height;
            wall.Peak(height);
        }
        if (flight == Flight.Sprint) sprint.Reset();
        DiscardFlight();
    }

    private void DiscardFlight() {
        flight = Flight.None;
        dive = Dive.None;
        floor = null;
    }

    internal void ClearComparisons() {
        groundPeak = sprintPeak = wallPeak = pogoHeight = null;
        context = null;
        crest = null;
    }

    internal void Reset() {
        DiscardFlight();
        ruler.Hide();
    }
}
