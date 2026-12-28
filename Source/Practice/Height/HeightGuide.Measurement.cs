using SpeedrunGym.Game;
using SpeedrunGym.Techniques.InputTiming;
using SpeedrunGym.Techniques.Movement;
using UnityEngine;

namespace SpeedrunGym.Movement;

internal sealed partial class HeightGuide {
    private enum Flight { None, Ground, Sprint, Wall, Pogo }

    private readonly JumpSurface terrain = new();
    private JumpSurface.Floor? floor;
    private JumpPhysics? physics;
    private DownspikeProfile? thrust;
    private Flight flight;
    private WallJump? wallLaunch;
    private float startY;
    private double launchedAt;
    private float? groundPeak, sprintPeak, wallPeak, pogoHeight;

    private bool RiseExpired(double now) => now > StepJump.RiseWindow.DeadlineAfter(launchedAt);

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
        ruler = new RulerSnapshot {
            Visible = true,
            Right = Right(hero.cState.facingRight),
            Takeoff = flight == Flight.Pogo ? floor!.Value.Y : hero.Bounds.min.y,
            Target = target,
            Previous = settings.ShowPrevious.Value ? previous : null,
            ShowMeter = flight == Flight.Wall &&
                settings.WallHeight.Value is WallHeightMode.WithTiming or WallHeightMode.EveryWallJump,
            Pogo = flight == Flight.Pogo
        };
    }

    private void Takeoff(Jump launch) {
        var hero = HeroController.UnsafeInstance;
        if (!hero || hero!.cState.wallJumping || hero.cState.doubleJumping) return;
        // A Stepjump repress can trigger HeroJump twice in one ascent.
        // Keep the original takeoff until the apex, a landing or an interruption.
        if (flight is Flight.Ground or Flight.Sprint && !launch.UsedLedgeGrace && !RiseExpired(launch.Time)) return;

        Begin(hero, launch.Time, launch.Height);
        if (launch.Sprinting) {
            if (launch.UsedLedgeGrace) return;
            if (settings.SprintGuide.Value && JumpPhysics.CanMeasure(hero, false) &&
                terrain.FlatFloor(hero) is { } surface) {
                floor = surface;
                flight = Flight.Sprint;
                Show(hero, HeightReference.Full, sprintPeak);
            }
            else if (settings.SprintGuide.Value || settings.GroundGuide.Value) Show(hero, null);
            return;
        }

        if (!settings.GroundGuide.Value && !settings.PogoGuide.Value) return;
        bool supported = JumpPhysics.CanMeasure(hero, false);
        if (supported && settings.PogoGuide.Value && BeginPogo(hero)) return;
        if (supported && settings.GroundGuide.Value) {
            flight = Flight.Ground;
            Show(hero, HeightReference.Full, groundPeak);
        }
        else Show(hero, null);
    }

    private bool AllWalls => settings.WallHeight.Value is WallHeightMode.EveryWallJump or WallHeightMode.LinesOnly;

    /// <summary>
    /// Queue and cling timing can share a launch. Both get the same rise, or null if the
    /// measurement ends early. A different launch must never inherit these callbacks.
    /// </summary>
    internal void AfterRise(WallJump launch, System.Action<float?> report) {
        if (ReferenceEquals(wallLaunch, launch)) afterRise += report;
        else report(null);
    }

    private bool Tracks(WallJump launch) =>
        settings.Enabled.Value && (AllWalls || settings[JumpRepress.Definition].Enabled.Value ||
            (launch.Queued || launch.ContactJump) && settings[QueuedWallJump.Definition].Enabled.Value ||
            launch.FromSlide && settings[WallCling.Definition].Enabled.Value);

    private void Takeoff(WallJump launch) {
        var hero = HeroController.UnsafeInstance;
        if (!hero) {
            ClearFlight();
            return;
        }
        bool wasVisible = ruler.Visible;
        Begin(hero!, launch.Time, ((Component)hero!).transform.position.y);
        if (Tracks(launch)) {
            flight = Flight.Wall;
            wallLaunch = launch;
        }
        if (flight == Flight.Wall && settings.WallHeight.Value != WallHeightMode.Off)
            Show(hero!, HeightReference.Wall, wallPeak);
        else if (wasVisible) Show(hero!, null);
    }

    private bool BeginPogo(HeroController hero) {
        if (DownspikeProfile.Read(hero) is not { } profile ||
            profile.Target(settings[NeutralPogo.Definition].LandingMarginMs!.Value) is not { } target ||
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
        if (flight == Flight.Pogo && ruler.Peak.HasValue && floor is { } surface && hero &&
            Valid(hero!) && thrust == DownspikeProfile.Read(hero!) && terrain.SameFloor(hero!, surface, .3f))
            pogoHeight = ruler.Peak;
        Interrupt();
        ClearFlight();
    }

    private bool Valid(HeroController hero) =>
        physics == JumpPhysics.Read(hero) && floor is not { Stable: false } &&
        JumpPhysics.CanMeasure(hero, flight == Flight.Wall);

    private void AtPeak(Apex peak) {
        if (flight is Flight.None or Flight.Pogo) return;
        var hero = HeroController.UnsafeInstance;
        if (!hero || RiseExpired(peak.Time) || !Valid(hero!)) {
            Finish(null);
            return;
        }
        Finish(peak.Height - startY);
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
}
