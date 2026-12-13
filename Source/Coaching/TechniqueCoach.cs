using System;
using BepInEx.Configuration;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker;
using SpeedrunGym.Source;
using SpeedrunGym.Source.Moves;
using UnityEngine;

namespace SpeedrunGym.Coaching;

internal static class TechniqueCoach {
    internal static ConfigEntry<bool> PogoDashes = null!;
    internal static ConfigEntry<bool> JumpDashes = null!;
    internal static ConfigEntry<bool> NeedleDashResets = null!;
    internal static ConfigEntry<bool> StepJumps = null!;
    internal static ConfigEntry<bool> CoyoteJumps = null!;
    internal static bool JumpPressedThisFrame { get; private set; }

    private const double AttemptTimeoutMs = 1500;
    private const double FollowUpTimeoutMs = 400;
    private static ButtonTracker jumpButton;
    private static ButtonTracker dashButton;
    private static ButtonTracker attackButton;
    private static int sampledFrame = -1;
    private static int lastJumpFrame = -1;
    private static int lastDashFrame = -1;
    private static int lastShuttleFrame = -1;
    private static bool dashPressedThisFrame;
    private static bool attackPressedThisFrame;
    private static bool wasGrounded;
    private static bool wasSprinting;
    private static CoachTime? leftGroundAt;
    private static CoachTime? coyoteWindowClosedAt;
    private static CoachTime? coyotePressAt;
    private static bool sawCoyoteOpportunity;
    private static CoachTime? dashReleasedAt;
    private static CoachTime? jumpQueuedAt;
    private static CoachTime? landedAt;
    private static bool groundJumpRequested;
    private static bool coyoteRequested;
    private static CoachTime? lastAttackAt;
    private static bool cooldownResetObserved;
    private static PogoAttempt pogo;
    private static JumpDashAttempt jumpDash;
    private static NeedleAttempt needle;
    private static StepAttempt step;

    private struct PogoAttempt {
        internal bool Active;
        internal bool Attacked;
        internal bool AttackRequested;
        internal bool DashHeldAtAttack;
        internal bool DashRequested;
        internal CoachTime StartedAt;
        internal ActionWindow AttackWindow;
        internal ActionWindow DashWindow;
        internal CoachInterval? AttackDelay;
    }

    private struct JumpDashAttempt {
        internal bool Active;
        internal bool Requested;
        internal CoachTime JumpedAt;
        internal ActionWindow DashWindow;
    }

    private struct NeedleAttempt {
        internal bool Active;
        internal bool ResetConfirmed;
        internal bool AttackRequested;
        internal CoachTime DashedAt;
        internal ActionWindow AttackWindow;
    }

    private struct StepAttempt {
        internal bool Active;
        internal bool Buffered;
        internal bool InAnticipation;
        internal bool JumpStarted;
        internal CoachTime StartedAt;
        internal StepJumpInputs Inputs;
        internal float StartHeight;
        internal float PeakHeight;
    }

    internal static void BindConfig(ConfigFile config) {
        PogoDashes = config.Bind("Coaching - Movement", "Pogo dashes", true,
            "Coach sprint jump, release Sprint, down attack, then restart Sprint. Measures executed transitions and accepted buffers.");
        JumpDashes = config.Bind("Coaching - Movement", "Jump dashes", false,
            "Coach short jump into air dash. Jump and Dash may execute in the same frame.");
        StepJumps = config.Bind("Coaching - Movement", "Stepjumps and lazyman jumps", false,
            "Observe buffered sprint jumps and the release, repress and hold used for stepjumps. Reports actual height without assuming a fixed ideal.");
        CoyoteJumps = config.Bind("Coaching - Movement", "Coyote jumps", false,
            "Confirm ground jumps that execute after leaving a ledge. Does not grade route-dependent jump distance.");
        NeedleDashResets = config.Bind("Coaching - Combat", "Needle dash resets", false,
            "Coach needle attack, dash cooldown reset, then the next needle attack using the current crest's recovery.");
        AdvancedTechniqueDetector.BindConfig(config);
    }

    internal static bool CanObserve(HeroController? hero) {
        if (!hero || !hero!.isActiveAndEnabled || !CoachFeedback.Enabled.Value) return false;
        var state = hero.cState;
        return state is not null && !state.dead && !state.hazardDeath && !state.hazardRespawning
            && !state.transitioning && !state.isPaused && !state.isInCutsceneMovement
            && !state.recoiling && !state.recoilFrozen && Time.timeScale > 0;
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        if (sampledFrame == now.Frame) return;
        sampledFrame = now.Frame;

        var actions = hero.inputHandler.inputActions;
        var jumpEdge = jumpButton.Observe(actions.Jump.IsPressed);
        JumpPressedThisFrame = jumpEdge == ButtonEdge.Pressed;
        var dashEdge = dashButton.Observe(actions.Dash.IsPressed);
        var attackEdge = attackButton.Observe(actions.Attack.IsPressed);
        dashPressedThisFrame = dashEdge == ButtonEdge.Pressed;
        attackPressedThisFrame = attackEdge == ButtonEdge.Pressed;
        bool grounded = hero.cState.onGround;
        if (wasGrounded && !grounded && !hero.cState.jumping && !hero.cState.wallJumping
            && !hero.cState.doubleJumping) leftGroundAt = now;
        if (grounded) {
            leftGroundAt = coyoteWindowClosedAt = coyotePressAt = null;
            sawCoyoteOpportunity = false;
        }
        if (grounded && !wasGrounded) landedAt = now;
        wasGrounded = grounded;

        if (CoyoteJumps.Value && leftGroundAt is { } departure
            && (now - departure).Milliseconds <= FollowUpTimeoutMs) {
            bool jumpAvailable = hero.CanJump();
            if (jumpEdge == ButtonEdge.Pressed && !jumpAvailable) coyotePressAt = now;
        }

        if (dashEdge == ButtonEdge.Released) dashReleasedAt = now;
        if (hero.jumpQueuing && (hero.cState.dashing || hero.cState.isSprinting)) jumpQueuedAt ??= now;
        else if (!hero.jumpQueuing && !hero.cState.shuttleCock) jumpQueuedAt = null;

        if (pogo.Active) {
            if (pogo.Attacked) {
                pogo.DashWindow.Observe(now, hero.CanDash(), hero.dashQueuing);
                if (dashPressedThisFrame || hero.dashQueuing) pogo.DashRequested = true;
            } else {
                pogo.AttackWindow.Observe(now, hero.CanDownAttack(), hero.attackQueuing);
                if ((attackPressedThisFrame || hero.attackQueuing) && actions.Down.IsPressed) {
                    pogo.AttackRequested = true;
                    pogo.DashHeldAtAttack = actions.Dash.IsPressed;
                }
            }
        }

        if (jumpDash.Active) {
            jumpDash.DashWindow.Observe(now, hero.CanDash(), hero.dashQueuing);
            if (dashPressedThisFrame || hero.dashQueuing) jumpDash.Requested = true;
        }
        if (needle.Active) {
            needle.AttackWindow.Observe(now, hero.CanAttack(), hero.attackQueuing);
            if (attackPressedThisFrame || hero.attackQueuing) needle.AttackRequested = true;
        }
        if (step.Active) ObserveStepJump(hero, now, jumpEdge);

        AdvancedTechniqueDetector.PreHeroUpdate(hero);
    }

    internal static void LateUpdate() {
        var hero = HeroController.UnsafeInstance;
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;

        // Sprint may resume through its FSM without another HeroDash call.
        bool sprinting = hero.cState.isSprinting;
        if (pogo.Attacked && sprinting && !wasSprinting && !hero.cState.downSpiking
            && !hero.cState.downSpikeAntic) CompletePogo(now);
        wasSprinting = sprinting;

        bool landed = hero.cState.onGround;
        if (pogo.Active && ((now - pogo.StartedAt).Milliseconds > AttemptTimeoutMs
            || landed && landedAt is { } landing && landing.Seconds >= pogo.StartedAt.Seconds
                && (now - landing).Milliseconds > FollowUpTimeoutMs)) {
            if (!pogo.Attacked && pogo.AttackRequested)
                CoachFeedback.Report("pogo-dash", "Pogo dash", CoachVerdict.Missed,
                    pogo.DashHeldAtAttack ? "Release Sprint before the down attack."
                        : "The pogo did not start. Buffer Down and Attack after releasing Sprint.");
            else if (pogo.Attacked && pogo.DashRequested)
                CoachFeedback.Report("pogo-dash", "Pogo dash", CoachVerdict.Missed,
                    "The next dash did not start. Repress Sprint as the pogo finishes.");
            pogo = default;
        }
        if (jumpDash.Active && (landed || (now - jumpDash.JumpedAt).Milliseconds > AttemptTimeoutMs)) {
            if (jumpDash.Requested)
                CoachFeedback.Report("jump-dash", "Jump dash", CoachVerdict.Missed,
                    "The air dash did not start. Press Jump and Dash together after landing.");
            jumpDash = default;
        }
        if (needle.Active && (now - needle.DashedAt).Milliseconds > AttemptTimeoutMs) {
            if (needle.AttackRequested)
                CoachFeedback.Report("needle-reset", "Needle dash reset", CoachVerdict.Missed,
                    "The follow-up attack did not start. Buffer Attack after the dash.");
            needle = default;
        }
        if (coyotePressAt is { } pressed && !hero.jumpQueuing && !hero.queuedWallJumpInterrupt) {
            if (lastJumpFrame < pressed.Frame && !hero.cState.wallJumping) {
                CoachFeedback.Report("coyote-jump", "Coyote jump",
                    coyoteWindowClosedAt is not null ? CoachVerdict.Missed : CoachVerdict.Observed,
                    "The airborne ground jump did not start. Buffer Jump before leaving the ledge.",
                    coyoteWindowClosedAt is { } closed
                        ? $"Pressed {CoachFeedback.FormatInterval((pressed - closed).NonNegative)} after the ground-jump opportunity was observed closed"
                        : "The ground-jump opportunity was not observed");
            }
            coyotePressAt = null;
        }
        AdvancedTechniqueDetector.LateUpdate(hero);
    }

    internal static void BeforeGroundJump(HeroController hero) {
        if (!CanObserve(hero)) return;
        groundJumpRequested = hero.CanJump();
        coyoteRequested = groundJumpRequested && !hero.cState.onGround && !hero.cState.wallJumping
            && !hero.cState.doubleJumping && !hero.cState.downSpikeBouncing;
    }

    internal static void OnJump(HeroController hero) {
        if (!CanObserve(hero) || lastJumpFrame == Time.frameCount) return;
        var now = CoachTime.Now;
        lastJumpFrame = now.Frame;
        PogoEndlagDetector.OnJump();
        if (hero.cState.shuttleCock && lastShuttleFrame != now.Frame) OnSprintJump(hero);

        CompleteCoyote(now);
        if (JumpDashes.Value && groundJumpRequested && lastShuttleFrame != now.Frame && !hero.cState.shuttleCock) {
            jumpDash = new() { Active = true, JumpedAt = now, Requested = dashPressedThisFrame || hero.dashQueuing };
            jumpDash.DashWindow.Begin(now, hero.CanDash());
        }
        groundJumpRequested = false;
        coyoteRequested = false;
    }

    internal static void OnSprintJump(HeroController hero) {
        if (!CanObserve(hero) || lastShuttleFrame == Time.frameCount) return;
        var now = CoachTime.Now;
        lastShuttleFrame = now.Frame;
        CompleteCoyote(now);
        jumpDash = default;
        if (PogoDashes.Value && hero.Config.DownSlashType == HeroControllerConfig.DownSlashTypes.DownSpike) {
            var actions = hero.inputHandler.inputActions;
            pogo = new() {
                Active = true, StartedAt = now,
                AttackRequested = (attackPressedThisFrame || hero.attackQueuing) && actions.Down.IsPressed,
                DashHeldAtAttack = actions.Dash.IsPressed,
            };
            pogo.AttackWindow.Begin(now, hero.CanDownAttack());
        }
        if (step.Active) {
            step.JumpStarted = true;
        } else if (StepJumps.Value && dashReleasedAt is { } released
            && (now - released).Milliseconds <= FollowUpTimeoutMs) {
            float height = hero.transform.position.y;
            step = new() {
                Active = true, JumpStarted = true, StartedAt = now, StartHeight = height, PeakHeight = height,
                Buffered = jumpQueuedAt is { } queued && queued.Frame <= now.Frame,
            };
        }
        jumpQueuedAt = null;
    }

    internal static void OnEnterState(Fsm fsm, FsmState state) {
        AdvancedTechniqueDetector.OnEnterState(fsm, state);
        if (!StepJumps.Value) return;
        var hero = HeroController.UnsafeInstance;
        if (!CanObserve(hero) || !hero.sprintFSM || hero.sprintFSM.Fsm != fsm) return;

        if (state.Name == "Jump Antic" && dashReleasedAt is { } released
            && (CoachTime.Now - released).Milliseconds <= FollowUpTimeoutMs) {
            float height = hero.transform.position.y;
            step = new() {
                Active = true, InAnticipation = true, StartedAt = CoachTime.Now,
                StartHeight = height, PeakHeight = height,
                Buffered = jumpQueuedAt is not null || hero.jumpQueuing,
            };
        } else if (step.Active && step.InAnticipation) {
            step.InAnticipation = false;
            if (state.Name != "Jump") step = default;
        }
    }

    internal static void OnDownAttack(HeroController hero) {
        if (!CanObserve(hero)) return;
        SawtoothDetector.OnDownAttack(hero);
        if (!PogoDashes.Value || !pogo.Active || pogo.Attacked) return;
        if (hero.Config.DownSlashType != HeroControllerConfig.DownSlashTypes.DownSpike) return;
        var now = CoachTime.Now;
        pogo.AttackDelay = pogo.AttackWindow.Complete(now);
        pogo.Attacked = true;
        pogo.DashRequested = hero.dashQueuing || hero.inputHandler.inputActions.Dash.IsPressed;
        pogo.DashWindow.Begin(now, hero.CanDash());
        if (pogo.AttackDelay is { } delay) {
            var verdict = CoachFeedback.DelayVerdict(delay);
            CoachFeedback.Report("pogo-dash", "Pogo dash", verdict,
                verdict == CoachVerdict.Good ? "Pogo started promptly. Repress Sprint to continue."
                    : "Buffer Down and Attack sooner after releasing Sprint.",
                CoachFeedback.FormatDelay("Pogo", delay));
        } else {
            CoachFeedback.Report("pogo-dash", "Pogo dash", CoachVerdict.Observed,
                "Pogo followed the sprint jump. Repress Sprint to continue.",
                "The earliest pogo opportunity was not observed");
        }
        jumpDash = default;
        step = default;
    }

    internal static void OnDash(HeroController hero) {
        if (!CanObserve(hero) || lastDashFrame == Time.frameCount) return;
        var now = CoachTime.Now;
        lastDashFrame = now.Frame;
        if (pogo.Active && pogo.Attacked) CompletePogo(now);
        if (jumpDash.Active && !hero.cState.onGround) CompleteJumpDash(now);

        if (NeedleDashResets.Value && lastAttackAt is { } attacked
            && (now - attacked).Milliseconds <= AttemptTimeoutMs) {
            needle = new() {
                Active = true, DashedAt = now, ResetConfirmed = cooldownResetObserved,
                AttackRequested = hero.attackQueuing,
            };
            needle.AttackWindow.Begin(now, hero.CanAttack());
        }
        cooldownResetObserved = false;
        AdvancedTechniqueDetector.OnDash(hero);
    }

    internal static void OnAttack(HeroController hero, AttackDirection direction) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        if (NeedleDashResets.Value && needle.Active && now.Frame >= needle.DashedAt.Frame) {
            if (needle.ResetConfirmed)
                CoachFeedback.ReportDelay("needle-reset", "Needle dash reset", needle.AttackWindow.Complete(now),
                    "The dash reset recovery and the next needle attack started.",
                    "The reset worked. Buffer the next Attack sooner.");
            else
                CoachFeedback.Report("needle-reset", "Needle dash reset", CoachVerdict.Observed,
                    "Attack, dash and follow-up registered.", "A needle cooldown reset was not observed");
            needle = default;
        }
        lastAttackAt = now;
        cooldownResetObserved = false;
        AdvancedTechniqueDetector.OnAttack(hero, direction);
    }

    internal static void OnCooldownReset(float before, float after) {
        if (before > 0 && after < before) cooldownResetObserved = true;
    }

    internal static void OnDashEligibility(HeroController hero, bool available) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        if (pogo.Active && pogo.Attacked) pogo.DashWindow.ObserveAvailability(now, available);
        if (jumpDash.Active) jumpDash.DashWindow.ObserveAvailability(now, available);
    }

    internal static void OnAttackEligibility(HeroController hero, bool available) {
        if (needle.Active && CanObserve(hero)) needle.AttackWindow.ObserveAvailability(CoachTime.Now, available);
    }

    internal static void OnPogoEligibility(HeroController hero, bool available) {
        if (pogo.Active && !pogo.Attacked && CanObserve(hero))
            pogo.AttackWindow.ObserveAvailability(CoachTime.Now, available);
    }

    internal static void OnJumpEligibility(HeroController hero, bool available) {
        if (!CanObserve(hero)) return;
        PogoEndlagDetector.OnJumpEligibility(available);
        if (!CoyoteJumps.Value || leftGroundAt is null || hero.cState.jumping || hero.cState.wallJumping
            || hero.cState.doubleJumping || hero.cState.downSpikeBouncing) return;
        if (available) {
            sawCoyoteOpportunity = true;
            coyoteWindowClosedAt = null;
        } else if (sawCoyoteOpportunity) {
            coyoteWindowClosedAt ??= CoachTime.Now;
        }
    }

    internal static void OnJumpInputCleared() {
        jumpButton.IgnoreLogicalReset();
        if (step.Active) step.Inputs.OnLogicalReset();
    }

    internal static void OnActionsInputCleared() {
        OnJumpInputCleared();
        dashButton.IgnoreLogicalReset();
        attackButton.IgnoreLogicalReset();
    }

    private static void CompletePogo(CoachTime now) {
        var dashDelay = pogo.DashWindow.Complete(now);
        var attackDelay = pogo.AttackDelay;
        if (dashDelay is { } dash && attackDelay is { } attack) {
            var slower = dash.Milliseconds >= attack.Milliseconds ? dash : attack;
            var verdict = CoachFeedback.DelayVerdict(slower);
            string correction = verdict == CoachVerdict.Good ? "Pogo chained into the next dash."
                : dash.Milliseconds >= attack.Milliseconds ? "Repress Sprint sooner as the pogo finishes."
                : "Buffer Down and Attack sooner after releasing Sprint.";
            CoachFeedback.Report("pogo-dash", "Pogo dash", verdict, correction,
                $"{CoachFeedback.FormatDelay("Pogo", attack)}\n{CoachFeedback.FormatDelay("Dash", dash)}");
        } else {
            CoachFeedback.Report("pogo-dash", "Pogo dash", CoachVerdict.Observed,
                "Sprint jump, pogo and next dash registered.",
                dashDelay is { } observed ? CoachFeedback.FormatDelay("Dash", observed)
                    : "The earliest action opportunity was not observed");
        }
        pogo = default;
    }

    private static void CompleteJumpDash(CoachTime now) {
        CoachFeedback.ReportDelay("jump-dash", "Jump dash", jumpDash.DashWindow.Complete(now),
            "The air dash followed the jump.", "Start the dash sooner. Jump and Dash can share a frame.");
        jumpDash = default;
    }

    private static void CompleteCoyote(CoachTime now) {
        if (CoyoteJumps.Value && coyoteRequested) {
            CoachFeedback.Report("coyote-jump", "Coyote jump", CoachVerdict.Good,
                "The jump executed after leaving the ledge.",
                leftGroundAt is { } left ? $"Jumped {CoachFeedback.FormatInterval(now - left)} after leaving ground"
                    : "The game accepted the airborne ground jump");
        }
        coyoteRequested = sawCoyoteOpportunity = false;
        coyotePressAt = leftGroundAt = coyoteWindowClosedAt = null;
    }

    private static void ObserveStepJump(HeroController hero, CoachTime now, ButtonEdge jumpEdge) {
        step.PeakHeight = Math.Max(step.PeakHeight, hero.transform.position.y);
        step.Inputs.Observe(jumpEdge, step.InAnticipation, now);

        if (!step.JumpStarted) {
            if ((now - step.StartedAt).Milliseconds > AttemptTimeoutMs) step = default;
            return;
        }
        bool passedPeak = hero.rb2d.linearVelocity.y <= 0 && (now - step.StartedAt).Milliseconds > 80;
        if (!passedPeak && !hero.cState.onGround && (now - step.StartedAt).Milliseconds < AttemptTimeoutMs) return;
        var inputs = step.Inputs;
        string name = inputs.Released ? "Stepjump" : "Lazyman jump";
        string correction = inputs.Repressed ? "Release and repress registered. Keep Jump held on the next attempt."
            : inputs.Released ? "Jump was released without a repress. Repress and hold for a stepjump."
            : "Sprint jump observed. Keep Jump held for the lazyman variant.";
        string detail = $"Observed rise {step.PeakHeight - step.StartHeight:0.00} units";
        if (inputs.RepressDelay is { } repress) detail += $"\nRepress {CoachFeedback.FormatInterval(repress)} after release";
        if (!step.Buffered) detail += "\nThe jump buffer was not observed";
        var verdict = CoachVerdict.Observed;
        if (inputs.ReleasedInAnticipation && inputs.HoldBroken) {
            verdict = CoachVerdict.Almost;
            correction = "Jump was released again after the repress. Keep it held through the rise.";
        } else if (inputs.ReleasedInAnticipation && !inputs.HoldUncertain && inputs.RepressDelay is { } measured
            && hero.inputHandler.inputActions.Jump.IsPressed) {
            verdict = measured.Frames <= 1 ? CoachVerdict.Good : CoachFeedback.DelayVerdict(measured);
            correction = verdict == CoachVerdict.Good ? "Released during the peck, then repressed and held Jump."
                : "The release caught the peck. Repress Jump sooner and keep it held.";
        } else if (inputs.ReleasedInAnticipation && !inputs.Repressed) {
            verdict = CoachVerdict.Almost;
            correction = "The release caught the peck. Repress Jump and hold it through the rise.";
        }
        CoachFeedback.Report("stepjump", name, verdict, correction, detail);
        step = default;
    }

    internal static void Reset() {
        jumpButton = default;
        dashButton = default;
        attackButton = default;
        sampledFrame = lastJumpFrame = lastDashFrame = lastShuttleFrame = -1;
        JumpPressedThisFrame = false;
        dashPressedThisFrame = attackPressedThisFrame = false;
        wasGrounded = wasSprinting = groundJumpRequested = coyoteRequested = cooldownResetObserved = false;
        leftGroundAt = dashReleasedAt = jumpQueuedAt = landedAt = lastAttackAt = null;
        coyoteWindowClosedAt = coyotePressAt = null;
        sawCoyoteOpportunity = false;
        pogo = default;
        jumpDash = default;
        needle = default;
        step = default;
        AdvancedTechniqueDetector.Reset();
    }
}

[HarmonyPatch]
internal static class TechniqueCoachPatches {
    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.CanJump))]
    private static void JumpEligibility(HeroController __instance, bool __result) =>
        TechniqueCoach.OnJumpEligibility(__instance, __result);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.CanDash))]
    private static void DashEligibility(HeroController __instance, bool __result) =>
        TechniqueCoach.OnDashEligibility(__instance, __result);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.CanAttack))]
    private static void AttackEligibility(HeroController __instance, bool __result) =>
        TechniqueCoach.OnAttackEligibility(__instance, __result);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.CanDownAttack))]
    private static void PogoEligibility(HeroController __instance, bool __result) =>
        TechniqueCoach.OnPogoEligibility(__instance, __result);

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroJump), typeof(bool))]
    private static void BeforeJump(HeroController __instance) {
        try { TechniqueCoach.BeforeGroundJump(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnHeroJumped))]
    private static void Jumped(HeroController __instance) {
        try { TechniqueCoach.OnJump(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnShuttleCockJump))]
    private static void SprintJumped(HeroController __instance) {
        try { TechniqueCoach.OnSprintJump(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void DownAttacked(HeroController __instance) {
        try {
            var state = __instance.cState;
            if (state.downSpikeAntic || state.downSpiking || state.downAttacking)
                TechniqueCoach.OnDownAttack(__instance);
        } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroDash))]
    private static void Dashed(HeroController __instance) {
        try {
            if (__instance.cState.dashing || __instance.cState.airDashing || __instance.cState.isSprinting)
                TechniqueCoach.OnDash(__instance);
        } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Attack))]
    private static void Attacked(HeroController __instance, AttackDirection attackDir) {
        try {
            if (__instance.cState.attacking) TechniqueCoach.OnAttack(__instance, attackDir);
        } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetAttacksDash))]
    private static void BeforeCooldownReset(HeroController __instance, out float __state) => __state = __instance.attack_cooldown;

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetAttacksDash))]
    private static void CooldownReset(HeroController __instance, float __state) =>
        TechniqueCoach.OnCooldownReset(__state, __instance.attack_cooldown);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearJumpInputState))]
    private static void JumpInputCleared() => TechniqueCoach.OnJumpInputCleared();

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearActionsInputState))]
    private static void ActionsInputCleared() => TechniqueCoach.OnActionsInputCleared();
}
