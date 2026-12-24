using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using UnityEngine;

namespace SpeedrunGym.Game;

internal sealed class JumpHeightReader(Settings settings, WallJumps walls, SprintJumps sprints, Action<float> heightNotice) {
    private enum Reading { None, Ground, Sprint, Wall, BeforeThrust, Descending, Thrust }

    private readonly JumpRuler ruler = new();
    private float? launchFloor;
    private bool level;
    private Reading reading;
    private Tick takeoff;
    private JumpRise rise;
    private bool resuming, canThrust;

    private JumpPhysics? physics;
    private float? groundPeak, sprintPeak, wallPeak, pogoHeight;
    private HeroControllerConfig? crest;
    private ThrustProfile profile;

    internal bool Enabled { get; private set; }
    internal bool WatchDip { get; private set; }

    internal void Configure(Ability abilities) {
        canThrust = settings.PogoGuide.Value && (abilities & Ability.Downspike) != 0;
        WatchDip = settings.Enabled.Value && (sprints.WatchesDip || settings.StepHeight.Value != StepJumpMode.Off);
        Enabled = settings.Enabled.Value && (WatchDip || settings.AlwaysShowLines.Value || settings.GroundGuide.Value
            || canThrust || settings.SprintGuide.Value
            || settings.WallHeight.Value is WallHeightMode.EveryWallJump or WallHeightMode.LinesOnly
            || settings.WallHeight.Value == WallHeightMode.WithTiming && walls.Observed
            || walls.WallPeak.Observed || sprints.SprintPeak.Observed);
    }

    internal IEnumerable<Control> Controls(PracticeInputs input) {
        if (!Enabled) yield break;
        if (WatchDip) yield return input.Dash;
        if (WatchDip || settings.ShowCloak.Value || settings.SprintGuide.Value) yield return input.Jump;
    }

    internal RulerSnapshot Ruler => ruler.Read(settings.Enabled.Value && settings.AlwaysShowLines.Value, settings.ShowPrevious.Value);

    internal void BeforeHero(HeroController hero, ControlState jump, Ability abilities) {
        if (reading == Reading.Sprint && !jump.Held) rise.Release();
        if (!ruler.Active || !settings.ShowCloak.Value) return;
        bool ready = jump.Pressed && !hero.cState.onGround && (abilities & Ability.Cloak) != 0;
        ruler.Press(ready ? Feet(hero) : null);
    }

    internal void ClearInput() {
        rise.Release();
        ruler.Press(null);
    }

    internal bool Measuring => reading != Reading.None;
    internal bool Visible => ruler.Active || settings.AlwaysShowLines.Value;

    // BecomeAirborne lifts the body before the jump returns.
    internal void BeforeJump(HeroController hero) {
        if (canThrust) launchFloor = Feet(hero);
    }

    internal void Jump(HeroController hero, Tick now, bool sprint, bool fromLedge, bool held, float? landingMarginMs) {
        if (hero.cState.wallJumping || hero.cState.doubleJumping) return;
        if (reading == Reading.Sprint && sprints.Rejump) return;
        if (!sprint && resuming && reading is Reading.Ground or Reading.BeforeThrust) {
            resuming = false;
            ruler.Press(null);
            return;
        }
        if (reading != Reading.None) Interrupt(hero);
        if (sprint && fromLedge) {
            sprints.CancelDip();
            Reset();
            return;
        }
        if (sprint) {
            bool guide = settings.SprintGuide.Value;
            bool measure = guide || sprints.SprintPeak.Observed;
            if (!measure && !sprints.MeasuringDip && !settings.GroundGuide.Value) return;
            sprints.SprintTakeoff(now, held);
            Begin(hero, now, Reading.Sprint, held);
            level = measure && Unassisted(hero);
            if (!level) sprints.SprintCancelled.Emit(now);
            if (guide || settings.GroundGuide.Value)
                Guide(hero, guide && level, sprintPeak);
            if (!level && !sprints.MeasuringDip) Finish();
            return;
        }
        if (!settings.GroundGuide.Value && !canThrust) return;
        Begin(hero, now, Reading.Ground, held);
        bool supported = Unassisted(hero);
        if (supported && !fromLedge && canThrust && landingMarginMs is { } margin && AimThrust(hero, margin)) return;
        bool show = supported && settings.GroundGuide.Value;
        Guide(hero, show, groundPeak);
        if (!show) Finish();
    }

    private static float Feet(HeroController hero) => hero.col2d.bounds.min.y;

    private void Guide(HeroController hero, bool show, float? previous) =>
        ruler.Begin(Feet(hero), hero.cState.facingRight, settings.Side.Value,
            show ? HeightReference.Full : null, show ? previous : null);

    private void Begin(HeroController hero, Tick now, Reading kind, bool held) {
        if (physics is not { } previous || !previous.Matches(hero)) {
            ClearComparisons();
            physics = new JumpPhysics(hero);
        }
        reading = kind;
        takeoff = now;
        rise = new JumpRise(hero.rb2d.position.y, held);
    }

    internal void WallJump(HeroController hero, Tick now, bool timed) {
        var mode = settings.WallHeight.Value;
        bool show = mode == WallHeightMode.EveryWallJump || mode == WallHeightMode.WithTiming && timed;
        if (show || walls.MeasuringWall) Begin(hero, now, Reading.Wall, false);
        if (show || mode == WallHeightMode.LinesOnly || ruler.Active)
            ruler.Begin(Feet(hero), hero.cState.facingRight, settings.Side.Value,
                show ? HeightReference.Wall : null, show ? wallPeak : null, show ? RulerMode.Wall : RulerMode.LinesOnly);
    }

    private bool AimThrust(HeroController hero, float margin) {
        if (!hero.Config.DownspikeThrusts || hero.cState.shuttleCock) return false;
        var thrust = ThrustReader.Profile(hero);
        if (thrust.Target(margin) is not { } target) return false;
        if (!SameThrust(hero)) pogoHeight = null;
        crest = hero.Config;
        profile = thrust;
        reading = Reading.BeforeThrust;
        float floor = launchFloor ?? Feet(hero);
        ruler.Begin(floor, hero.cState.facingRight, settings.Side.Value, target, pogoHeight, RulerMode.Pogo);
        return true;
    }

    private bool SameThrust(HeroController hero) => canThrust && crest == hero.Config && !hero.cState.shuttleCock
        && profile.Matches(ThrustReader.Profile(hero));

    internal void Thrust(HeroController hero) {
        if (reading is not (Reading.BeforeThrust or Reading.Descending) || Ruler.Takeoff is not { } floorY) return;
        float height = Feet(hero) - floorY;
        if (!SameThrust(hero) || !Unassisted(hero) || height <= 0 || !float.IsFinite(height)) {
            Finish();
            return;
        }
        reading = Reading.Thrust;
        ruler.Peak = height;
    }

    internal void Land(HeroController hero) {
        if (reading == Reading.Thrust && Ruler.Takeoff is { } floorY && SameThrust(hero) &&
            Unassisted(hero) && Mathf.Abs(Feet(hero) - floorY) <= .04f) pogoHeight = ruler.Peak;
        launchFloor = null;
        Interrupt(hero);
        ruler.Hide();
    }

    internal void AfterHero(HeroController hero, Tick now, bool held) {
        var state = hero.cState;
        if (ruler.Active) {
            bool spiking = state.downSpikeAntic || state.downSpiking || state.downSpikeRecovery;
            ruler.Observe(spiking, state.floating, state.doubleJumping);
        }
        else if (settings.AlwaysShowLines.Value) ruler.Orient(state.facingRight, settings.Side.Value);
        if (reading == Reading.None) return;
        if (physics is not { } current || !current.Matches(hero)) {
            ClearComparisons();
            Interrupt(hero);
            return;
        }
        if (!now.Within(takeoff, 1500) || !Unassisted(hero)) {
            Interrupt(hero);
            return;
        }
        if (reading is Reading.BeforeThrust or Reading.Descending or Reading.Thrust) {
            if (!SameThrust(hero)) Finish();
            if (reading != Reading.BeforeThrust || state.downSpikeAntic) return;
        }
        if (state.wallScrambling || state.downSpiking || state.attacking && !state.downSpikeAntic) {
            Interrupt(hero);
            return;
        }
        rise.Sample(hero.rb2d.position.y);
        bool ascending = hero.rb2d.linearVelocity.y > 0;
        resuming = !state.jumping && ascending;
        if (ascending || state.jumping || state.downSpikeAntic || rise.Height <= 0) return;
        if (reading is Reading.Ground or Reading.BeforeThrust && hero.ledgeBufferSteps > 0) return;
        Peak(held);
    }

    private void Peak(bool held) {
        switch (reading) {
            case Reading.Wall:
                WallTop(rise.Height);
                return;
            case Reading.Sprint:
                if (level) sprintPeak = rise.Height;
                var (peak, reported) = sprints.SprintTop(rise, level, held);
                var mode = settings.StepHeight.Value;
                if (!reported && (peak.Rejump || peak.Holding && peak.Held) && (mode == StepJumpMode.EveryJump ||
                    mode == (peak.Gained ? StepJumpMode.OnlyStepjump : StepJumpMode.WarnNonStepjump)))
                    heightNotice(peak.Extra);
                break;
            case Reading.BeforeThrust:
                // A neutral pogo measures the start of the thrust, which can follow the apex.
                if (settings.GroundGuide.Value) groundPeak = rise.Height;
                reading = Reading.Descending;
                return;
            case Reading.Ground:
                groundPeak = rise.Height;
                break;
        }
        if (ruler.Active) ruler.Peak = rise.Height;
        Finish();
    }

    internal void Collision(HeroController hero, Collision2D collision) {
        for (int i = 0; i < collision.contactCount; ++i) {
            float y = collision.GetContact(i).normal.y;
            if (reading == Reading.Wall ? Mathf.Abs(y) <= .005f : y >= .995f) continue;
            Interrupt(hero);
            return;
        }
    }

    internal void Interrupt(HeroController hero) {
        if (reading == Reading.Wall) {
            bool valid = physics is { } previous && previous.Matches(hero);
            if (valid) rise.Sample(hero.rb2d.position.y);
            WallTop(valid && rise.Height > 0 ? rise.Height : null);
            return;
        }
        if (reading == Reading.Sprint) {
            if (level) sprints.SprintCancelled.Emit(takeoff);
            sprints.CancelDip();
        }
        Finish();
    }

    private void WallTop(float? height) {
        if (ruler.WallMeter && height.HasValue) wallPeak = ruler.Peak = height;
        Finish();
        walls.WallTop(height);
    }

    private void Finish() {
        reading = Reading.None;
        level = false;
        resuming = false;
    }

    internal void Reset() {
        launchFloor = null;
        Finish();
        ruler.Hide();
    }

    internal void ClearComparisons() {
        groundPeak = sprintPeak = wallPeak = pogoHeight = null;
        physics = null;
        crest = null;
    }

    private bool Unassisted(HeroController hero) {
        var s = hero.cState;
        return !s.swimming && !s.inUpdraft && !s.inWindRegion && !s.onConveyor && !s.onConveyorV
            && !s.wallSliding && !s.wallClinging && !s.isTouchingSlopeLeft && !s.isTouchingSlopeRight
            && !s.mantling && !s.isBinding && !s.bouncing && !s.shroomBouncing && !s.casting
            && !s.castRecoiling && !s.isToolThrowing && !s.superDashing && !s.evading
            && !s.whipLashing && !s.isFrosted && !s.dashing && !s.airDashing && !s.doubleJumping
            && !s.floating && !s.downSpikeBouncing && (reading == Reading.Wall ? !s.shuttleCock : !s.touchingWall && !s.wallJumping);
    }

    private readonly struct JumpPhysics(HeroController hero) {
        private readonly float speed = hero.JUMP_SPEED;
        private readonly int steps = hero.JUMP_STEPS;
        private readonly float gravity = hero.DEFAULT_GRAVITY;
        private readonly float hang = hero.AIR_HANG_GRAVITY;
        private readonly float world = Physics2D.gravity.y;
        private readonly float tick = Time.fixedDeltaTime;

        internal bool Matches(HeroController current) => speed == current.JUMP_SPEED && steps == current.JUMP_STEPS
            && gravity == current.DEFAULT_GRAVITY && hang == current.AIR_HANG_GRAVITY
            && world == Physics2D.gravity.y && tick == Time.fixedDeltaTime;
    }
}
