using System;
using R3;
using SpeedrunGym.Configuration;
using SpeedrunGym.Game;
using SpeedrunGym.Game.Hooks;
using SpeedrunGym.Inputs;
using SpeedrunGym.Techniques.InputTiming;
using SpeedrunGym.Techniques.Movement;
using UnityEngine;

namespace SpeedrunGym.Movement;

/// <summary>
/// Tracks one ascent from the game's takeoff, apex and landing callbacks.
/// The ruler can stay visible after the measurement ends.
/// </summary>
internal sealed class HeightGuide(Settings settings) : IDisposable {
    private enum Flight { None, Ground, Sprint, Wall, Pogo }

    private readonly record struct WallPractice(WallHeightMode Mode, bool Repress, bool Queued, bool Cling) {
        private bool All => Repress || Mode is WallHeightMode.EveryWallJump or WallHeightMode.LinesOnly;
        internal bool Enabled => All || Queued || Cling;

        internal bool Includes(WallJump launch) =>
            All || Queued && (launch.Queued || launch.ContactJump) || Cling && launch.FromSlide;
    }

    private readonly record struct Guides(bool Ground, bool Sprint, bool Pogo, bool Cloak, WallPractice Walls);
    private Guides guides;
    private DisposableBag subscriptions;
    private RulerSnapshot ruler;
    private float? pendingCloak;

    private Action<float?>? afterRise;
    private bool facedRight;

    private readonly JumpSurface terrain = new();
    private JumpSurface.Floor? floor;
    private JumpPhysics? physics;
    private DownspikeProfile? thrust;
    private Flight flight;
    private WallJump? wallLaunch;
    private float startY;
    private double launchedAt;
    private float? groundPeak, sprintPeak, wallPeak, pogoHeight;

    private Guides ReadGuides() {
        if (!settings.Enabled.Value) return default;
        var walls = new WallPractice(
            settings.WallHeight.Value,
            settings[JumpRepress.Definition].Enabled.Value,
            settings[QueuedWallJump.Definition].Enabled.Value,
            settings[WallCling.Definition].Enabled.Value);
        return new Guides(settings.GroundGuide.Value, settings.SprintGuide.Value,
            settings.PogoGuide.Value, settings.ShowCloak.Value, walls);
    }

    /// <summary>
    /// Keep the flight and its comparison marks when an unrelated setting changes.
    /// </summary>
    internal void Configure() {
        var next = ReadGuides();
        // A margin edit changes the current band without changing any subscriptions.
        if (next.Pogo && ruler.Pogo && thrust is { } profile)
            ruler = ruler with { Target = PogoTarget(profile) };
        if (guides == next) return;
        var oldWallMode = guides.Walls.Mode;
        guides = next;
        subscriptions.Clear();
        bool keepFlight = flight switch {
            Flight.Ground => guides.Ground,
            Flight.Sprint => guides.Sprint,
            Flight.Pogo => guides.Pogo,
            Flight.Wall when wallLaunch != null => guides.Walls.Includes(wallLaunch),
            _ => false
        };
        if (!keepFlight) ClearFlight();
        else if (flight == Flight.Wall && oldWallMode != guides.Walls.Mode) ShowWall();
        if (!guides.Cloak) {
            pendingCloak = null;
            ruler = ruler with { Cloak = null };
        }

        bool ground = guides.Ground || guides.Sprint || guides.Pogo;
        if (!ground && !guides.Walls.Enabled) return;

        if (ground) Listen(Moves.Jump.Events, Takeoff);
        Listen(Moves.WallJump.Events, Takeoff);
        Listen(Moves.Apex.Events, AtPeak);
        Listen(Moves.Landing.Events, _ => Land());
        Listen(HeightHooks.HazardDeath, _ => ClearFlight());
        Listen(HeightHooks.Collided, Collision);
        if (guides.Pogo) Listen(HeightHooks.ThrustStarted, Thrust);
        if (guides.Cloak) Listen(Control.Jump.Events, CloakPress);

        Listen(Moves.Slash.Events, Swing);
        Listen(Moves.PogoContact.Events, _ => Interrupt());
        Listen(Moves.Dash.Events, _ => Interrupt());
        Listen(Moves.Clawline.Events, _ => Interrupt());
        Listen(Moves.SprintAttack.Events, _ => Interrupt());
        Listen(Moves.Casts.Events, _ => Interrupt());
        Listen(Moves.Bind.Events, _ => Interrupt());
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

    private bool RiseExpired(double now) => now > JumpRise.Window.DeadlineAfter(launchedAt);

    private void Begin(HeroController hero, double time, float height) {
        Interrupt();
        ClearFlight();
        var current = JumpPhysics.Read(hero);
        if (physics != current) {
            groundPeak = sprintPeak = wallPeak = pogoHeight = null;
            physics = current;
        }
        startY = height;
        launchedAt = time;
    }

    private void Show(HeroController hero, HeightReference? target, float? previous = null) {
        facedRight = hero.cState.facingRight;
        ruler = new RulerSnapshot {
            Visible = true,
            Takeoff = flight == Flight.Pogo ? floor!.Value.Y : hero.Bounds.min.y,
            Target = target,
            Previous = previous,
            Pogo = flight == Flight.Pogo
        };
    }

    private void Takeoff(Jump launch) {
        var hero = HeroController.UnsafeInstance;
        if (!hero || hero!.cState.wallJumping || hero.cState.doubleJumping) return;
        // A Stepjump repress can trigger HeroJump twice in one ascent.
        // Keep the original takeoff until the apex, a landing or an interruption.
        if (flight is Flight.Ground or Flight.Sprint or Flight.Pogo && !launch.UsedLedgeGrace && !RiseExpired(launch.Time)) return;

        Begin(hero, launch.Time, launch.Height);
        if (launch.Sprinting) {
            if (launch.UsedLedgeGrace) return;
            if (guides.Sprint && JumpPhysics.CanMeasure(hero, false) &&
                terrain.FlatFloor(hero) is { } surface) {
                floor = surface;
                flight = Flight.Sprint;
                Show(hero, HeightReference.Full, sprintPeak);
            }
            else if (guides.Sprint || guides.Ground) Show(hero, null);
            return;
        }

        if (!guides.Ground && !guides.Pogo) return;
        bool supported = JumpPhysics.CanMeasure(hero, false);
        if (supported && guides.Pogo && BeginPogo(hero)) return;
        if (supported && guides.Ground) {
            flight = Flight.Ground;
            Show(hero, HeightReference.Full, groundPeak);
        }
        else Show(hero, null);
    }

    /// <summary>
    /// Queue and cling timing can share a launch. Both get the same rise, or null if the
    /// measurement ends early. A different launch must never inherit these callbacks.
    /// </summary>
    internal void AfterRise(WallJump launch, Action<float?> report) {
        // A pin can connect the shared wall stream before the ruler subscribes.
        // Both listeners receive the same instance, whichever runs first.
        if (guides.Walls.Includes(launch)) Takeoff(launch);
        if (ReferenceEquals(wallLaunch, launch)) afterRise += report;
        else report(null);
    }

    private void Takeoff(WallJump launch) {
        if (ReferenceEquals(wallLaunch, launch)) return;
        var hero = HeroController.UnsafeInstance;
        if (!hero) {
            ClearFlight();
            return;
        }
        bool wasVisible = ruler.Visible;
        Begin(hero!, launch.Time, ((Component)hero!).transform.position.y);
        if (guides.Walls.Includes(launch)) {
            flight = Flight.Wall;
            wallLaunch = launch;
            Show(hero!, null);
            ShowWall(wasVisible);
        }
        else if (wasVisible) Show(hero!, null);
    }

    // Keep the launch position for a timed jump even while the meter is hidden.
    private void ShowWall(bool keepLines = false) {
        bool visible = guides.Walls.Mode != WallHeightMode.Off;
        ruler = ruler with {
            Visible = visible || keepLines,
            Target = visible ? HeightReference.Wall : null,
            Previous = visible ? wallPeak : null,
            ShowMeter = guides.Walls.Mode is WallHeightMode.WithTiming or WallHeightMode.EveryWallJump
        };
    }

    private HeightReference? PogoTarget(DownspikeProfile profile) =>
        profile.Target(settings[NeutralPogo.Definition].LandingMarginMs!.Value);

    private bool BeginPogo(HeroController hero) {
        if (DownspikeProfile.Read(hero) is not { } profile ||
            PogoTarget(profile) is not { } target ||
            terrain.FlatFloor(hero) is not { } surface) return false;
        if (thrust != profile) pogoHeight = null;
        thrust = profile;
        floor = surface;
        flight = Flight.Pogo;
        Show(hero, target, pogoHeight);
        return true;
    }

    private void Swing(Slash slash) {
        if (slash.Downspike && ruler.Visible) {
            // A downspike can start on the descent after we displayed the jump peak.
            if (flight == Flight.Pogo && !ruler.Pogo && thrust is { } profile)
                ruler = ruler with { Pogo = true, Target = PogoTarget(profile), Peak = null, Previous = pogoHeight };
            ruler = ruler with { Pinned = true };
            if (flight == Flight.Pogo && !ruler.Peak.HasValue) return;
        }
        Interrupt();
    }

    private void Thrust(HeroController hero) {
        if (flight != Flight.Pogo || floor is not { } surface) return;
        float height = hero.Bounds.min.y - surface.Y;
        if (height > 0 && float.IsFinite(height) && Valid(hero) && thrust == DownspikeProfile.Read(hero) &&
            terrain.SameFloor(hero, surface, Mathf.Max(.5f, height + .2f)))
            ruler = ruler with { Peak = height, Pinned = true };
        else Interrupt();
    }

    private void Land() {
        var hero = HeroController.UnsafeInstance;
        if (flight == Flight.Pogo && ruler.Pogo && ruler.Peak.HasValue && floor is { } surface && hero &&
            Valid(hero!) && thrust == DownspikeProfile.Read(hero!) && terrain.SameFloor(hero!, surface, .3f))
            pogoHeight = ruler.Peak;
        Interrupt();
        ClearFlight();
    }

    private bool Valid(HeroController hero) =>
        physics == JumpPhysics.Read(hero) && floor is not { Stable: false } &&
        JumpPhysics.CanMeasure(hero, flight == Flight.Wall);

    private void AtPeak(Apex peak) {
        if (flight == Flight.None) return;
        if (flight == Flight.Pogo && (!guides.Ground || ruler.Pinned || ruler.Peak.HasValue)) return;
        var hero = HeroController.UnsafeInstance;
        if (!hero || RiseExpired(peak.Time) || !Valid(hero!)) {
            Finish(null);
            return;
        }
        float rise = peak.Height - startY;
        if (flight == Flight.Pogo) {
            // Both guides are enabled. Until a downspike starts, this is a normal jump.
            if (rise > 0 && float.IsFinite(rise)) {
                ruler = ruler with { Pogo = false, Target = HeightReference.Full, Peak = rise, Previous = groundPeak };
                groundPeak = rise;
            }
            return;
        }
        Finish(rise);
    }

    private void Collision(Collision2D collision) {
        if (flight == Flight.None) return;
        for (int i = 0; i < collision.contactCount; i++) {
            float normal = collision.GetContact(i).normal.y;
            if (flight == Flight.Wall ? Mathf.Abs(normal) <= .005f : normal >= .995f) continue;
            Interrupt();
            return;
        }
    }

    private void Interrupt() {
        if (flight == Flight.Wall) {
            var hero = HeroController.UnsafeInstance;
            Finish(hero && !RiseExpired(Time.timeAsDouble) && physics == JumpPhysics.Read(hero!)
                ? ((Component)hero!).transform.position.y - startY : null);
        }
        else flight = Flight.None;
    }

    private void Finish(float? height) {
        var measured = flight;
        flight = Flight.None;
        if (height is { } rise && rise > 0 && float.IsFinite(rise)) {
            if (ruler.Target.HasValue) ruler = ruler with { Peak = rise };
            switch (measured) {
                case Flight.Ground: groundPeak = rise; break;
                case Flight.Sprint: sprintPeak = rise; break;
                case Flight.Wall: wallPeak = rise; break;
            }
        }
        else {
            height = null;
            ruler = ruler with { ShowMeter = false };
        }
        if (wallLaunch != null) {
            wallLaunch = null;
            var report = afterRise;
            afterRise = null;
            report?.Invoke(height);
        }
    }

    private void ClearFlight() {
        if (wallLaunch != null) Finish(null);
        flight = Flight.None;
        ruler = default;
        floor = null;
        pendingCloak = null;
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
        if (wallLaunch != null && RiseExpired(Time.timeAsDouble)) Finish(null);
        if (!hero || !settings.Enabled.Value) return default;
        if (!ruler.Visible) return settings.AlwaysShowLines.Value
            ? new RulerSnapshot { Visible = true, Right = Right(hero!.cState.facingRight) }
            : default;
        var state = hero!.cState;
        if (ruler.Pinned && !state.downSpikeAntic && !state.downSpiking && !state.downSpikeRecovery)
            ruler = ruler with { Pinned = false };
        return ruler with { Right = Right(facedRight), Previous = settings.ShowPrevious.Value ? ruler.Previous : null };
    }

    internal void ResetInputs() => pendingCloak = null;

    /// <summary>
    /// Discard the active measurement and comparison heights when leaving the room.
    /// </summary>
    internal void Reset(bool disconnect = false) {
        if (disconnect) {
            subscriptions.Clear();
            guides = default;
        }
        // The launch is already in history. Never show an old card in the restored room.
        afterRise = null;
        ClearFlight();
        physics = null;
        thrust = null;
        groundPeak = sprintPeak = wallPeak = pogoHeight = null;
    }

    public void Dispose() {
        afterRise = null;
        subscriptions.Dispose();
    }
}
