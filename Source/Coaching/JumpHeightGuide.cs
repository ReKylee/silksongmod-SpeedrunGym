using System;
using BepInEx.Configuration;
using HarmonyLib;
using HutongGames.PlayMaker;
using SpeedrunGym.Source;
using SpeedrunGym.Source.Moves;
using UnityEngine;

namespace SpeedrunGym.Coaching;

internal enum JumpHeightTechnique {
    NeutralPogo,
    SprintJump,
}

internal static partial class JumpHeightGuide {
    internal static ConfigEntry<bool> Enabled = null!;
    internal static ConfigEntry<JumpHeightTechnique> Technique = null!;

    private const float FloorTolerance = 0.04f;
    private const float MinimumResolution = 0.01f;
    private static readonly RaycastHit2D[] floorHits = new RaycastHit2D[8];
    private static readonly ContactFilter2D floorFilter = new() {
        useLayerMask = true, layerMask = HeroController.GROUND_LAYERS, useTriggers = false,
    };
    private static HeightReference? pogoReference;
    private static HeightReference? sprintReference;
    private static float? lastPogoHeight;
    private static float? lastSprintHeight;
    private static PhysicalContext context;
    private static bool hasContext;
    private static PogoFlight pogo;
    private static SprintFlight sprint;
    private static HeightView? view;
    private static JumpHeightTechnique? displayedTechnique;
    private static int lastSprintFrame = -1;
    private static bool inSprintAnticipation;
    private static bool sawSprintAnticipation;
    private static bool anticipationHoldBroken;
    private static bool anticipationHoldUncertain;
    private static CoachTime anticipationStartedAt;
    private static string status = "";
    private static string detail = "";
    private static HeightComparison? comparison;

    private struct Floor {
        internal float Y;
        internal Transform Transform;
        internal Vector3 Position;
        internal Quaternion Rotation;

        internal readonly bool Unchanged => Transform && Transform.position == Position && Transform.rotation == Rotation;
    }

    private struct PogoFlight {
        internal bool Active;
        internal bool Started;
        internal bool Finished;
        internal Floor Floor;
        internal float StartY;
        internal float StartHeight;
        internal float VerticalSpeed;
        internal PogoPhaseTimer Timer;
        internal CoachTime StartedAt;
        internal double Duration;
    }

    private struct SprintFlight {
        internal bool Active;
        internal bool Completed;
        internal bool Rising;
        internal bool HoldBroken;
        internal bool HoldUncertain;
        internal Floor Floor;
        internal float Peak;
        internal float PreviousHeight;
        internal float PreviousStep;
        internal CoachTime StartedAt;
    }

    // Only persistent physical settings belong here. Native gravity changes during
    // attacks must not invalidate a reference while that attack is in progress.
    private readonly struct PhysicalContext(HeroController hero) {
        private readonly HeroControllerConfig config = hero.Config;
        private readonly float downTime = hero.Config.DownSpikeTime;
        private readonly float downSpeed = hero.Config.DownspikeSpeed;
        private readonly float downAntic = hero.Config.DownSpikeAnticTime;
        private readonly float jumpSpeed = hero.JUMP_SPEED;
        private readonly float minJumpSpeed = hero.MIN_JUMP_SPEED;
        private readonly int jumpSteps = hero.JUMP_STEPS;
        private readonly int minJumpSteps = hero.JUMP_STEPS_MIN;
        private readonly float shuttleSpeed = hero.SHUTTLECOCK_SPEED;
        private readonly float floatSpeed = hero.FLOAT_SPEED;
        private readonly float defaultGravity = hero.DEFAULT_GRAVITY;
        private readonly float airHangGravity = hero.AIR_HANG_GRAVITY;
        private readonly Vector2 gravity = Physics2D.gravity;
        private readonly float fixedStep = Time.fixedDeltaTime;
        private readonly float scale = Mathf.Abs(hero.transform.lossyScale.y);

        internal bool Matches(HeroController hero) => config == hero.Config
            && downTime == hero.Config.DownSpikeTime && downSpeed == hero.Config.DownspikeSpeed
            && downAntic == hero.Config.DownSpikeAnticTime && jumpSpeed == hero.JUMP_SPEED
            && minJumpSpeed == hero.MIN_JUMP_SPEED && jumpSteps == hero.JUMP_STEPS
            && minJumpSteps == hero.JUMP_STEPS_MIN && shuttleSpeed == hero.SHUTTLECOCK_SPEED
            && floatSpeed == hero.FLOAT_SPEED && defaultGravity == hero.DEFAULT_GRAVITY
            && airHangGravity == hero.AIR_HANG_GRAVITY && gravity == Physics2D.gravity
            && fixedStep == Time.fixedDeltaTime && scale == Mathf.Abs(hero.transform.lossyScale.y);
    }

    internal static void BindConfig(ConfigFile config) {
        Enabled = config.Bind("Practice - Height", "Show height guide", false,
            "Show Hornet's live height, last attempt and a measured reference band. Calibrate on flat stationary ground.");
        Technique = config.Bind("Practice - Height", "Height technique", JumpHeightTechnique.NeutralPogo,
            "NeutralPogo shows the active pogo start height. SprintJump shows height above the launch floor.");
    }

    private static bool ObservePogos => PogoEndlagDetector.enabled.Value
        || Enabled.Value && Technique.Value == JumpHeightTechnique.NeutralPogo;

    private static bool ObserveSprintJumps => JumpTimingDetector.sprintjumpRelease.Value
        || Enabled.Value && Technique.Value == JumpHeightTechnique.SprintJump;

    private static bool CanObserve(HeroController hero) => TechniqueCoach.CanObserve(hero)
        && hero == HeroController.UnsafeInstance
        && (!SpeedrunGymPlugin.Instance || !SpeedrunGymPlugin.Instance.MenuCapturesInput);

    internal static void PreHeroUpdate(HeroController hero) {
        if (!ObservePogos && !ObserveSprintJumps) return;
        CheckContext(hero);
        bool held = TechniqueCoach.PhysicalJumpHeld ?? hero.inputHandler.inputActions.Jump.IsPressed;
        if (sprint.Active && !sprint.Completed && !held) sprint.HoldBroken = true;
        if (inSprintAnticipation && !held) anticipationHoldBroken = true;
        if (sawSprintAnticipation && (CoachTime.Now - anticipationStartedAt).Milliseconds > 1000)
            inSprintAnticipation = sawSprintAnticipation = false;
        if (pogo.Active && pogo.Started && !pogo.Finished)
            pogo.Timer.Observe(hero.downSpikeTimer, pogo.Duration);
    }

    internal static void LateUpdate() {
        var hero = HeroController.UnsafeInstance;
        if (!hero || !CanObserve(hero)) {
            Reset();
            return;
        }
        if (!ObservePogos && !ObserveSprintJumps) {
            view?.Hide();
            return;
        }

        CheckContext(hero);
        if (pogo.Active) UpdatePogo(hero);
        if (sprint.Active) UpdateSprint(hero);
        UpdateView(hero);
    }

    private static void CheckContext(HeroController hero) {
        if (hasContext && context.Matches(hero)) return;
        ClearReference();
        context = new PhysicalContext(hero);
        hasContext = true;
    }

    internal static void OnJump(HeroController hero) {
        if (!CanObserve(hero)) return;
        if (hero.cState.shuttleCock) {
            OnSprintJump(hero);
            return;
        }
        sprint = default;
        if (!ObservePogos || hero.cState.wallJumping || hero.cState.doubleJumping) return;
        CheckContext(hero);
        pogo = default;
        if (!SupportedEnvironment(hero) || !TryGetFlatFloor(hero, 0.5f, out var floor)) {
            SetStatus(JumpHeightTechnique.NeutralPogo, "Height target unavailable", "Start from flat stationary ground.");
            return;
        }

        pogo.Active = true;
        pogo.Floor = floor;
        SetStatus(JumpHeightTechnique.NeutralPogo, pogoReference.HasValue ? "Aim for the pogo start band" : "Calibration needed",
            pogoReference.HasValue ? "The band marks Hornet's feet when the active pogo begins." : PogoCalibrationPrompt);
    }

    internal static void OnSprintJump(HeroController hero) {
        if (!ObserveSprintJumps || !CanObserve(hero) || lastSprintFrame == Time.frameCount) return;
        CheckContext(hero);
        lastSprintFrame = Time.frameCount;
        pogo = default;
        sprint = default;
        bool heldDuringAnticipation = !anticipationHoldBroken;
        bool knownAnticipation = sawSprintAnticipation && !anticipationHoldUncertain;
        inSprintAnticipation = sawSprintAnticipation = false;
        anticipationHoldBroken = anticipationHoldUncertain = false;
        if (!SupportedEnvironment(hero) || !TryGetFlatFloor(hero, 0.5f, out var floor)) {
            SetStatus(JumpHeightTechnique.SprintJump, "Height target unavailable", "Start a sprint jump on flat stationary ground.");
            return;
        }

        float height = FootY(hero) - floor.Y;
        bool held = PhysicalInput.Read(hero.inputHandler.inputActions.Jump) ?? hero.inputHandler.inputActions.Jump.IsPressed;
        sprint = new SprintFlight {
            Active = true, Rising = hero.rb2d.linearVelocity.y > 0,
            HoldBroken = !held || !heldDuringAnticipation,
            HoldUncertain = !knownAnticipation,
            Floor = floor, Peak = height, PreviousHeight = height, StartedAt = CoachTime.Now,
        };
        SetStatus(JumpHeightTechnique.SprintJump, sprintReference.HasValue ? "Sprint jump height" : "Calibration needed",
            sprintReference.HasValue ? "Compare the peak with the full-hold reference." : SprintCalibrationPrompt);
    }

    internal static void OnInputCleared() {
        if (TechniqueCoach.PhysicalJumpHeld.HasValue) return;
        if (sprint.Active && !sprint.Completed) sprint.HoldUncertain = true;
        if (inSprintAnticipation) anticipationHoldUncertain = true;
    }

    internal static void OnEnterState(Fsm fsm, FsmState state) {
        if (!ObserveSprintJumps) return;
        var hero = HeroController.UnsafeInstance;
        if (!hero || !CanObserve(hero) || !hero.sprintFSM || hero.sprintFSM.Fsm != fsm) return;
        if (state.Name == "Jump Antic") {
            CheckContext(hero);
            inSprintAnticipation = sawSprintAnticipation = true;
            anticipationStartedAt = CoachTime.Now;
            anticipationHoldBroken = !(PhysicalInput.Read(hero.inputHandler.inputActions.Jump)
                ?? hero.inputHandler.inputActions.Jump.IsPressed);
            anticipationHoldUncertain = false;
        } else if (inSprintAnticipation) {
            if (!(PhysicalInput.Read(hero.inputHandler.inputActions.Jump) ?? hero.inputHandler.inputActions.Jump.IsPressed))
                anticipationHoldBroken = true;
            inSprintAnticipation = false;
            if (state.Name != "Jump") sawSprintAnticipation = false;
        }
    }

    private static void OnPogoStarted(HeroController hero) {
        if (!ObservePogos || !CanObserve(hero) || pogo.Started || hero.cState.shuttleCock
            || hero.Config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike
            || !hero.cState.downSpiking) return;
        if (!pogo.Active) {
            SetStatus(JumpHeightTechnique.NeutralPogo, "Height target unavailable", "Jump from flat stationary ground before the pogo.");
            return;
        }
        if (!pogo.Floor.Unchanged || !SupportedEnvironment(hero)
            || !TryGetFlatFloor(hero, Mathf.Max(0.5f, FootY(hero) - pogo.Floor.Y + 0.2f), out var floor)
            || Mathf.Abs(floor.Y - pogo.Floor.Y) > FloorTolerance) {
            InterruptPogo("The floor changed. Practice on one flat surface.");
            return;
        }

        pogo.Started = true;
        pogo.StartedAt = CoachTime.Now;
        pogo.Duration = hero.Config.DownSpikeTime;
        pogo.StartY = FootY(hero);
        pogo.StartHeight = pogo.StartY - pogo.Floor.Y;
        pogo.VerticalSpeed = Mathf.Max(0, -hero.rb2d.linearVelocity.y);
        pogo.Timer.Observe(hero.downSpikeTimer, pogo.Duration);
        lastPogoHeight = pogo.StartHeight;
        if (pogoReference is { } reference) {
            var result = reference.Compare(pogo.StartHeight);
            SetStatus(JumpHeightTechnique.NeutralPogo, result switch {
                HeightComparison.Below => "Pogo started below the band",
                HeightComparison.Above => "Pogo started above the band",
                _ => "Pogo started inside the band",
            }, "The landing confirms how much of the pogo was used.", result);
        }
    }

    private static void OnPogoFinished(HeroController hero) {
        if (!pogo.Active || !pogo.Started || pogo.Finished || !CanObserve(hero)) return;
        pogo.Finished = true;
        pogo.Timer.Observe(hero.downSpikeTimer, pogo.Duration);
        float feet = FootY(hero);
        bool finishedAboveFloor = !hero.cState.onGround && feet - pogo.Floor.Y > FloorTolerance
            && !TryGetFlatFloor(hero, FloorTolerance, out _);
        if (!pogo.Floor.Unchanged || !SupportedEnvironment(hero)) {
            InterruptPogo("Another movement interrupted the measurement.");
            return;
        }

        float sampleSeconds = Mathf.Max(Time.fixedDeltaTime, Time.deltaTime);
        float speed = Mathf.Max(pogo.VerticalSpeed, -hero.rb2d.linearVelocity.y);
        float resolution = Mathf.Max(MinimumResolution, speed * sampleSeconds);
        var reference = HeightReference.FromCompletedPogo(pogo.StartY - feet, resolution,
            (CoachTime.Now - pogo.StartedAt).Milliseconds / 1000, pogo.Duration,
            sampleSeconds, finishedAboveFloor, pogo.Timer.Completed);
        if (reference is { } measured) {
            pogoReference ??= measured;
            SetStatus(JumpHeightTechnique.NeutralPogo, "Full pogo reference recorded",
                "Next, use a shorter jump so the pogo finishes at the floor.");
        }
    }

    private static void OnGrounded(HeroController hero) {
        if (!pogo.Active || !pogo.Started || !CanObserve(hero) || !hero.cState.onGround) return;
        if (!pogo.Floor.Unchanged || !TryGetFlatFloor(hero, 0.3f, out var floor)
            || Mathf.Abs(floor.Y - pogo.Floor.Y) > FloorTolerance) {
            InterruptPogo("The landing floor differs from the launch floor.");
            return;
        }

        if (pogoReference is { } reference) {
            var result = reference.Compare(pogo.StartHeight);
            string message = result switch {
                HeightComparison.Below => "Start the pogo higher to use its full travel.",
                HeightComparison.Above => "Start the pogo lower to reach the floor sooner.",
                _ => "Start height matches the measured full-pogo travel.",
            };
            SetStatus(JumpHeightTechnique.NeutralPogo, result == HeightComparison.Within
                ? "Pogo height aligned" : "Adjust the pogo start height", message, result);
        } else {
            SetStatus(JumpHeightTechnique.NeutralPogo, "Pogo height measured", PogoCalibrationPrompt);
        }
        pogo.Active = false;
    }

    private static void UpdatePogo(HeroController hero) {
        if (!pogo.Floor.Unchanged || !SupportedEnvironment(hero) || hero.cState.dashing
            || hero.cState.airDashing || hero.cState.shuttleCock || hero.cState.downSpikeBouncing
            || hero.cState.doubleJumping || hero.cState.wallJumping || hero.cState.floating) {
            InterruptPogo("Another movement interrupted the measurement.");
            return;
        }
        if (pogo.Started && hero.cState.downSpiking)
            pogo.VerticalSpeed = Mathf.Max(pogo.VerticalSpeed, -hero.rb2d.linearVelocity.y);
        if (pogo.Started && !pogo.Finished && !hero.cState.downSpiking && !hero.cState.downSpikeAntic
            && !hero.cState.downSpikeRecovery && !hero.cState.onGround) {
            InterruptPogo("The pogo ended without an observable full phase.");
            return;
        }
        if (hero.cState.onGround && pogo.Started) OnGrounded(hero);
        else if (hero.cState.onGround && !pogo.Started) pogo.Active = false;
        else if (pogo.Started && (CoachTime.Now - pogo.StartedAt).Milliseconds > 2500)
            InterruptPogo("The pogo did not return to the launch floor.");
    }

    private static void UpdateSprint(HeroController hero) {
        var state = hero.cState;
        if (sprint.Completed) {
            if (state.onGround || !sprint.Floor.Unchanged) sprint.Active = false;
            return;
        }
        if (!sprint.Floor.Unchanged || !SupportedEnvironment(hero) || state.dashing || state.airDashing
            || state.attacking || state.downSpikeAntic || state.downSpiking || state.downSpikeBouncing
            || state.doubleJumping || state.wallJumping || state.floating || state.isBinding || state.isToolThrowing
            || (CoachTime.Now - sprint.StartedAt).Milliseconds > 2500) {
            InterruptSprint("Another movement interrupted the height measurement.");
            return;
        }

        float height = FootY(hero) - sprint.Floor.Y;
        float step = Mathf.Abs(height - sprint.PreviousHeight);
        sprint.Peak = Mathf.Max(sprint.Peak, height);
        float velocity = hero.rb2d.linearVelocity.y;
        if (sprint.Rising && velocity <= 0 && !state.onGround) {
            CompleteSprint(Mathf.Max(MinimumResolution, Mathf.Max(step, sprint.PreviousStep)));
            return;
        }
        if (state.onGround && CoachTime.Now.Frame > sprint.StartedAt.Frame) {
            InterruptSprint("The peak was not observed.");
            return;
        }

        sprint.Rising |= velocity > 0;
        if (step > 0) {
            sprint.PreviousStep = step;
            sprint.PreviousHeight = height;
        }
    }

    private static void CompleteSprint(float resolution) {
        sprint.Completed = true;
        lastSprintHeight = sprint.Peak;
        var measured = HeightReference.FromFullHoldJump(sprint.Peak, resolution,
            !sprint.HoldBroken && !sprint.HoldUncertain, true);
        if (measured is { } fullHold && sprintReference is null) {
            sprintReference = fullHold;
            SetStatus(JumpHeightTechnique.SprintJump, "Full-hold height recorded",
                "The band is the observed peak with Jump held throughout.");
            if (JumpTimingDetector.sprintjumpRelease.Value)
                CoachFeedback.Report("sprint-height", "Sprint jump height", CoachVerdict.Observed,
                    "Full-hold peak recorded. Use this reference for the next jump.", $"Peak {sprint.Peak:0.00} units above the launch floor");
            return;
        }

        if (sprintReference is not { } reference) {
            SetStatus(JumpHeightTechnique.SprintJump, "Sprint jump height measured", SprintCalibrationPrompt);
            if (JumpTimingDetector.sprintjumpRelease.Value)
                CoachFeedback.Report("sprint-height", "Sprint jump height", CoachVerdict.Observed,
                    "Peak measured. Hold Jump through a complete sprint jump to record a full-height reference.",
                    $"Peak {sprint.Peak:0.00} units above the launch floor");
            return;
        }

        var result = reference.Compare(sprint.Peak);
        string correction = result switch {
            HeightComparison.Below when !sprint.HoldUncertain => "Hold Jump longer to reach the full-hold reference.",
            HeightComparison.Below => "Peak was below the reference. A game input reset made the hold uncertain.",
            HeightComparison.Above => "Peak exceeded the reference. This jump is not a normal full-hold comparison.",
            _ => "Peak reached the measured full-hold band.",
        };
        if (measured.HasValue && result != HeightComparison.Within)
            correction = "This full-hold peak differed from the reference. Clear it and calibrate again on flat ground.";
        SetStatus(JumpHeightTechnique.SprintJump, result == HeightComparison.Within
            ? "Full-hold height reached" : "Sprint jump height measured", correction, result);
        if (JumpTimingDetector.sprintjumpRelease.Value) {
            var verdict = result == HeightComparison.Within ? CoachVerdict.Good
                : measured.HasValue ? CoachVerdict.Observed
                : result == HeightComparison.Below && !sprint.HoldUncertain ? CoachVerdict.Almost : CoachVerdict.Observed;
            CoachFeedback.Report("sprint-height", "Sprint jump height", verdict, correction,
                $"Peak {sprint.Peak:0.00} units above the launch floor\nFull-hold band {reference.Minimum:0.00} to {reference.Maximum:0.00}");
        }
    }

    private static bool SupportedEnvironment(HeroController hero) {
        var state = hero.cState;
        return !state.swimming && !state.inUpdraft && !state.inWindRegion && !state.onConveyor
            && !state.onConveyorV && !state.touchingWall && !state.wallSliding && !state.wallClinging
            && !state.isTouchingSlopeLeft && !state.isTouchingSlopeRight && !state.mantling
            && !state.isBinding && !state.bouncing && !state.shroomBouncing && !state.casting
            && !state.castRecoiling && !state.isToolThrowing && !state.superDashing
            && !state.evading && !state.whipLashing && !state.isFrosted;
    }

    private static float FootY(HeroController hero) => hero.col2d.bounds.min.y;

    private static bool TryGetFlatFloor(HeroController hero, float distance, out Floor floor) {
        floor = default;
        if (!hero.col2d) return false;
        var bounds = hero.col2d.bounds;
        float y = bounds.min.y + 0.08f;
        float spread = bounds.extents.x * 0.65f;
        if (!TryFloorHit(new Vector2(bounds.center.x, y), distance + 0.08f, out var middle)
            || !TryFloorHit(new Vector2(bounds.center.x - spread, y), distance + 0.08f, out var left)
            || !TryFloorHit(new Vector2(bounds.center.x + spread, y), distance + 0.08f, out var right)
            || Mathf.Abs(left.point.y - middle.point.y) > FloorTolerance
            || Mathf.Abs(right.point.y - middle.point.y) > FloorTolerance) return false;

        var transform = middle.collider.transform;
        floor = new Floor { Y = middle.point.y, Transform = transform, Position = transform.position, Rotation = transform.rotation };
        return true;
    }

    private static bool TryFloorHit(Vector2 origin, float distance, out RaycastHit2D nearest) {
        nearest = default;
        int count = Physics2D.Raycast(origin, Vector2.down, floorFilter, floorHits, distance);
        if (count == floorHits.Length) return false;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++) {
            var hit = floorHits[i];
            if (!hit.collider || hit.collider.isTrigger || hit.distance >= best) continue;
            best = hit.distance;
            nearest = hit;
        }
        if (!nearest.collider || nearest.normal.y < 0.995f) return false;
        var body = nearest.collider.attachedRigidbody;
        return !body || body.bodyType == RigidbodyType2D.Static;
    }

    private static void OnCollision(Collision2D collision) {
        if (!pogo.Active && !sprint.Active) return;
        for (int i = 0; i < collision.contactCount; i++) {
            if (collision.GetContact(i).normal.y >= 0.995f) continue;
            if (pogo.Active) InterruptPogo("A wall, ceiling or slope interrupted the measurement.");
            if (sprint.Active) InterruptSprint("A wall, ceiling or slope interrupted the measurement.");
            return;
        }
    }

    private static void InterruptPogo(string reason) {
        pogo = default;
        SetStatus(JumpHeightTechnique.NeutralPogo, "Height target unavailable", reason);
    }

    private static void InterruptSprint(string reason) {
        sprint = default;
        SetStatus(JumpHeightTechnique.SprintJump, "Height target unavailable", reason);
    }

    private const string PogoCalibrationPrompt = "Calibrate: full jump, then pogo. Let it finish above the floor.";
    private const string SprintCalibrationPrompt = "Calibrate: sprint jump and hold Jump through the peak.";

    private static void SetStatus(JumpHeightTechnique technique, string title, string explanation, HeightComparison? result = null) {
        if (Technique.Value != technique) return;
        displayedTechnique = technique;
        status = title;
        detail = explanation;
        comparison = result;
    }

    private static void UpdateView(HeroController hero) {
        if (!Enabled.Value) {
            view?.Hide();
            return;
        }
        bool neutral = Technique.Value == JumpHeightTechnique.NeutralPogo;
        var reference = neutral ? pogoReference : sprintReference;
        if (displayedTechnique != Technique.Value) {
            SetStatus(Technique.Value, reference.HasValue ? "Measured height reference" : "Calibration needed",
                reference.HasValue ? "Jump from flat stationary ground to compare heights."
                    : neutral ? PogoCalibrationPrompt : SprintCalibrationPrompt);
        }
        if (neutral && hero.Config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike)
            SetStatus(Technique.Value, "Height target unavailable", "This crest does not use the measured downspike motion.");

        bool active = neutral ? pogo.Active : sprint.Active;
        float floorY = active ? (neutral ? pogo.Floor.Y : sprint.Floor.Y) : FootY(hero);
        bool showRuler = active || hero.cState.onGround && SupportedEnvironment(hero);
        view ??= new HeightView();
        view.Show(hero, neutral, floorY, reference, neutral ? lastPogoHeight : lastSprintHeight,
            status, detail, comparison, showRuler);
    }

    internal static void Reset() {
        pogo = default;
        sprint = default;
        lastSprintFrame = -1;
        inSprintAnticipation = sawSprintAnticipation = false;
        anticipationHoldBroken = anticipationHoldUncertain = false;
        displayedTechnique = null;
        view?.Hide();
    }

    internal static void ClearReference() {
        Reset();
        pogoReference = sprintReference = null;
        lastPogoHeight = lastSprintHeight = null;
        hasContext = false;
    }

    internal static void OnSceneLoaded() {
        ClearReference();
        view?.ResetCamera();
    }

    internal static void Dispose() {
        ClearReference();
        view?.Dispose();
        view = null;
    }

    [HarmonyPatch]
    private static class Patches {
        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnHeroJumped))]
        private static void OnHeroJumped(HeroController __instance) {
            try { OnJump(__instance); } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnShuttleCockJump))]
        private static void OnShuttleCockJump(HeroController __instance) {
            try { OnSprintJump(__instance); } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Downspike))]
        private static void UpdateDownspike(HeroController __instance) {
            try { OnPogoStarted(__instance); } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(Downspike), nameof(Downspike.StartSlash))]
        private static void StartPogo(Downspike __instance) {
            try {
                var hero = HeroController.UnsafeInstance;
                if (hero && __instance == hero.currentDownspike) OnPogoStarted(hero);
            } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), typeof(bool))]
        private static void FinishDownspike(HeroController __instance) {
            try { OnPogoFinished(__instance); } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.FinishDownspike), new Type[0])]
        private static void FinishDownspikeDefault(HeroController __instance) {
            try { OnPogoFinished(__instance); } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.BackOnGround), typeof(bool))]
        private static void BackOnGround(HeroController __instance) {
            try { OnGrounded(__instance); } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnCollisionEnter2D))]
        private static void CollisionEnter(HeroController __instance, Collision2D collision) {
            try {
                if (__instance == HeroController.UnsafeInstance) OnCollision(collision);
            } catch (Exception e) { Log.Error(e); }
        }

        [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnCollisionStay2D))]
        private static void CollisionStay(HeroController __instance, Collision2D collision) {
            try {
                if (__instance == HeroController.UnsafeInstance) OnCollision(collision);
            } catch (Exception e) { Log.Error(e); }
        }
    }
}
