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
    internal static bool StepJumps => TechniqueCatalog.IsEnabled("stepjump") || TechniqueCatalog.IsEnabled("lazyman-jump");
    internal static ConfigEntry<bool> CoyoteJumps = null!;
    internal static bool JumpPressedThisFrame { get; private set; }
    internal static bool? PhysicalJumpHeld { get; private set; }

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
    private static bool? physicalDashHeld;
    private static bool? physicalAttackHeld;
    private static bool wasGrounded;
    private static bool wasSprinting;
    private static CoyoteJumpAttempt coyote;
    private static CoachTime? dashReleasedAt;
    private static CoachTime? jumpQueuedAt;
    private static CoachTime? landedAt;
    private static bool groundJumpRequested;
    private static CoachInterval? pendingPogoAttackDelay;
    private static CoachInterval? pendingPogoDashDelay;
    private static CoachInterval? pendingJumpDashDelay;
    private static bool wasSlashing;
    private static bool wasDashing;
    private static int lastSwingFrame = -1;
    internal static string NeedleTrace { get; private set; } = "";
    private static PogoAttempt pogo;
    private static JumpDashAttempt jumpDash;
    private static NeedleResetAttempt needle;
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
        PogoDashes = TechniqueCatalog.Get("pogo-dash").Enabled;
        JumpDashes = TechniqueCatalog.Get("jump-dash").Enabled;
        CoyoteJumps = TechniqueCatalog.Get("coyote-jump").Enabled;
        NeedleDashResets = TechniqueCatalog.Get("needle-reset").Enabled;
        AdvancedTechniqueDetector.BindConfig(config);
    }

    internal static bool CanObserve(HeroController? hero) => Time.timeScale > 0 && HasPlayableHero(hero);

    internal static bool HasPlayableHero(HeroController? hero) {
        if (!hero || !hero!.isActiveAndEnabled || !CoachFeedback.Enabled.Value) return false;
        var state = hero.cState;
        return state is not null && !state.dead && !state.hazardDeath && !state.hazardRespawning
            && !state.transitioning && !state.isPaused && !state.isInCutsceneMovement
            && !state.recoiling && !state.recoilFrozen;
    }

    internal static void PreHeroUpdate(HeroController hero) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        if (sampledFrame == now.Frame) return;
        sampledFrame = now.Frame;

        ObserveNeedleState(hero, now);
        var actions = hero.inputHandler.inputActions;
        PhysicalJumpHeld = PhysicalInput.Read(actions.Jump);
        physicalDashHeld = PhysicalInput.Read(actions.Dash);
        physicalAttackHeld = PhysicalInput.Read(actions.Attack);
        var jumpEdge = jumpButton.Observe(PhysicalJumpHeld ?? actions.Jump.IsPressed);
        JumpPressedThisFrame = jumpEdge == ButtonEdge.Pressed;
        var dashEdge = dashButton.Observe(physicalDashHeld ?? actions.Dash.IsPressed);
        var attackEdge = attackButton.Observe(physicalAttackHeld ?? actions.Attack.IsPressed);
        dashPressedThisFrame = dashEdge == ButtonEdge.Pressed;
        attackPressedThisFrame = attackEdge == ButtonEdge.Pressed;
        bool grounded = hero.cState.onGround;
        coyote.ObserveGround(now, grounded, IsJumpOrBounce(hero));
        if (grounded && !wasGrounded) landedAt = now;
        wasGrounded = grounded;

        if (CoyoteJumps.Value && coyote.LeftGroundAt is { } departure
            && (now - departure).Milliseconds <= FollowUpTimeoutMs) {
            bool jumpAvailable = hero.CanJump();
            if (jumpEdge == ButtonEdge.Pressed && !jumpAvailable) coyote.MissedPress(now);
        }
        groundJumpRequested = false;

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
                    pogo.DashHeldAtAttack = physicalDashHeld ?? actions.Dash.IsPressed;
                }
            }
        }

        if (jumpDash.Active) {
            jumpDash.DashWindow.Observe(now, hero.CanDash(), hero.dashQueuing);
            if (dashPressedThisFrame || hero.dashQueuing) jumpDash.Requested = true;
        }
        if (NeedleDashResets.Value && (dashPressedThisFrame || hero.dashQueuing))
            needle.RequestDash(now, AttemptTimeoutMs, grounded, hero.airDashed);
        if (needle.WaitingForAttack) {
            needle.ObserveAvailability(now, hero.CanAttack(), hero.attackQueuing);
            if (attackPressedThisFrame || hero.attackQueuing) needle.AttackRequested = true;
        }
        if (step.Active) ObserveStepJump(hero, now, jumpEdge);

        AdvancedTechniqueDetector.PreHeroUpdate(hero);
    }

    internal static void LateUpdate() {
        var hero = HeroController.UnsafeInstance;
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;

        ObserveNeedleState(hero, now);
        if (needle.WaitingForAttack) needle.ObserveAvailability(now, hero.CanAttack(), hero.attackQueuing);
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
                        : "Press Down and Attack sooner.",
                    compactMessage: pogo.DashHeldAtAttack ? "Release Sprint" : "Attack sooner");
            else if (pogo.Attacked && pogo.DashRequested)
                CoachFeedback.Report("pogo-dash", "Pogo dash", CoachVerdict.Missed,
                    "Repress Sprint as the pogo finishes.", compactMessage: "Repress Sprint");
            pogo = default;
        }
        if (jumpDash.Active && (landed || (now - jumpDash.JumpedAt).Milliseconds > AttemptTimeoutMs)) {
            if (jumpDash.Requested)
                CoachFeedback.Report("jump-dash", "Jump dash", CoachVerdict.Missed,
                    "Press Jump and Dash together.", compactMessage: "Jump + Dash");
            jumpDash = default;
        }
        if (needle.Active && (now - needle.StartedAt).Milliseconds > AttemptTimeoutMs) {
            ReportNeedleAttempt(null);
            needle = default;
        }
        if (coyote.MissedPressAt is { } pressed && !hero.jumpQueuing && !hero.queuedWallJumpInterrupt) {
            if (lastJumpFrame < pressed.Frame && !hero.cState.wallJumping) {
                var late = coyote.WindowClosedAt is { } closed ? (pressed - closed).NonNegative : (CoachInterval?)null;
                CoachFeedback.Report("coyote-jump", "Coyote jump",
                    late is not null ? CoachVerdict.Missed : CoachVerdict.Observed,
                    "Buffer Jump before leaving the ledge.",
                    late is { } measured ? $"Jump {CoachFeedback.FormatInterval(measured)} after the window closed"
                        : "No ground-jump opportunity was observed",
                    late is { } offset ? new CoachMeasurement(CoachMetric.Coyote, offset.Milliseconds) : null,
                    compactMessage: "Buffer Jump");
            }
            coyote.ClearPress();
        }
        coyote.ObserveGround(now, hero.cState.onGround, IsJumpOrBounce(hero));
        AdvancedTechniqueDetector.LateUpdate(hero);
    }

    internal static void BeforeGroundJump(HeroController hero) {
        if (!CanObserve(hero)) return;
        // The caller may already have consumed the grace period. The later jump
        // callback confirms execution, so a second CanJump check is misleading.
        groundJumpRequested = true;
    }

    internal static void OnLeftGround(HeroController hero) {
        if (!CanObserve(hero) || hero.cState.onGround) return;
        coyote.LeaveGround(CoachTime.Now, groundJumpRequested || IsJumpOrBounce(hero), groundJumpRequested);
    }

    private static bool IsJumpOrBounce(HeroController hero) =>
        hero.cState.jumping || hero.cState.wallJumping || hero.cState.doubleJumping || hero.cState.downSpikeBouncing;

    internal static void OnJump(HeroController hero) {
        if (!CanObserve(hero) || lastJumpFrame == Time.frameCount) return;
        var now = CoachTime.Now;
        lastJumpFrame = now.Frame;
        PogoEndlagDetector.OnJump();
        if (hero.cState.shuttleCock && lastShuttleFrame != now.Frame) OnSprintJump(hero);

        if (groundJumpRequested) CompleteCoyote(now);
        if (JumpDashes.Value && groundJumpRequested && lastShuttleFrame != now.Frame && !hero.cState.shuttleCock) {
            jumpDash = new() { Active = true, JumpedAt = now, Requested = dashPressedThisFrame || hero.dashQueuing };
            jumpDash.DashWindow.Begin(now, hero.CanDash());
        }
        groundJumpRequested = false;
    }

    internal static void OnSprintJump(HeroController hero) {
        if (!CanObserve(hero) || lastShuttleFrame == Time.frameCount) return;
        var now = CoachTime.Now;
        lastShuttleFrame = now.Frame;
        CompleteCoyote(now);
        groundJumpRequested = false;
        jumpDash = default;
        if (PogoDashes.Value && hero.Config.DownSlashType == HeroControllerConfig.DownSlashTypes.DownSpike) {
            var actions = hero.inputHandler.inputActions;
            pogo = new() {
                Active = true, StartedAt = now,
                AttackRequested = (attackPressedThisFrame || hero.attackQueuing) && actions.Down.IsPressed,
                DashHeldAtAttack = physicalDashHeld ?? actions.Dash.IsPressed,
            };
            pogo.AttackWindow.Begin(now, hero.CanDownAttack());
        }
        if (step.Active) {
            step.JumpStarted = true;
        } else if (StepJumps && dashReleasedAt is { } released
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
        if (!StepJumps) return;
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
        pogo.AttackDelay = pendingPogoAttackDelay ?? pogo.AttackWindow.Complete(now);
        pendingPogoAttackDelay = null;
        pogo.Attacked = true;
        pogo.DashRequested = hero.dashQueuing || (physicalDashHeld ?? hero.inputHandler.inputActions.Dash.IsPressed);
        pogo.DashWindow.Begin(now, hero.CanDash());
        jumpDash = default;
        step = default;
    }

    internal static void BeforeDownAttack(HeroController hero) {
        if (!CanObserve(hero)) return;
        pendingPogoAttackDelay = pogo.Active && !pogo.Attacked ? pogo.AttackWindow.Complete(CoachTime.Now) : null;
    }

    internal static void BeforeDash(HeroController hero) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        pendingPogoDashDelay = pogo.Active && pogo.Attacked ? pogo.DashWindow.Complete(now) : null;
        pendingJumpDashDelay = jumpDash.Active ? jumpDash.DashWindow.Complete(now) : null;
        AdvancedTechniqueDetector.BeforeDash(hero, now);
    }

    // Crest actions can enter a slash or dash without going through Attack or HeroDash.
    // Observe rising edges as well as callbacks. A held button alone is never a swing.
    private static void ObserveNeedleState(HeroController hero, CoachTime now) {
        if (!NeedleDashResets.Value) return;
        var state = hero.cState;
        bool dashing = state.airDashing || state.dashing;
        bool attacking = state.attacking && !state.downSpiking && !state.downSpikeAntic;
        if (dashing && !wasDashing)
            StartNeedleDash(hero, now, state.airDashing || !state.onGround, hero.attack_cooldown);
        if (attacking && !wasSlashing && !needle.AlreadyCounted(now))
            ObserveSwing(now);
        wasDashing = dashing;
        wasSlashing = attacking;
        if (!dashing) needle.SampleRecovery(now, hero.attack_cooldown);
    }

    private static void StartNeedleDash(HeroController hero, CoachTime now, bool airborne, float cooldown) {
        wasDashing = true;
        if (needle.BeginDash(now, AttemptTimeoutMs, airborne, cooldown, hero.CanAttack(), hero.attackQueuing))
            NeedleTrace = "Dash registered. Waiting for the next swing.";
    }

    internal static void OnDash(HeroController hero, bool startedAirborne, float cooldownBeforeDash) {
        if (!HasPlayableHero(hero) || lastDashFrame == Time.frameCount) return;
        var now = CoachTime.Now;
        lastDashFrame = now.Frame;
        if (pogo.Active && pogo.Attacked) CompletePogo(now, pendingPogoDashDelay);
        if (jumpDash.Active && !hero.cState.onGround) CompleteJumpDash(now, pendingJumpDashDelay);
        pendingPogoDashDelay = pendingJumpDashDelay = null;

        if (NeedleDashResets.Value)
            StartNeedleDash(hero, now, startedAirborne, cooldownBeforeDash);
        AdvancedTechniqueDetector.OnDash(hero);
    }

    private static void ObserveSwing(CoachTime now) {
        if (needle.AlreadyCounted(now)) return;
        if (needle.Active && (now - needle.StartedAt).Milliseconds <= AttemptTimeoutMs) {
            ReportNeedleAttempt(now);
        } else {
            NeedleTrace = "Swing registered. Waiting for a dash.";
        }
        needle.ObserveAttack(now);
        wasSlashing = true;
    }

    internal static void OnAttack(HeroController hero, AttackDirection direction) {
        if (!HasPlayableHero(hero)) return;
        var now = CoachTime.Now;
        if (lastSwingFrame == now.Frame) return;
        lastSwingFrame = now.Frame;
        if (NeedleDashResets.Value)
            ObserveSwing(now);
        AdvancedTechniqueDetector.OnAttack(hero, direction, now);
    }

    internal static void BeforeAttack(HeroController hero) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        if (needle.WaitingForAttack) needle.ObserveAvailability(now, hero.CanAttack());
        AdvancedTechniqueDetector.BeforeAttack(hero, now);
    }

    internal static void OnNeedleSlash(NailAttackBase slash) {
        var hero = HeroController.UnsafeInstance;
        if (!HasPlayableHero(hero) || lastSwingFrame == Time.frameCount) return;
        if (slash == hero.normalSlash || slash == hero.alternateSlash || slash == hero.wallSlash)
            OnAttack(hero, AttackDirection.normal);
        else if (slash == hero.upSlash || slash == hero.altUpSlash)
            OnAttack(hero, AttackDirection.upward);
        else if (slash == hero.downSlash || slash == hero.altDownSlash)
            OnAttack(hero, AttackDirection.downward);
    }

    internal static void OnCooldownReset(HeroController hero, float before, float after) {
        if (!HasPlayableHero(hero) || !NeedleDashResets.Value) return;
        needle.ObserveCooldownReset(CoachTime.Now, AttemptTimeoutMs, before, after);
    }

    internal static void OnDashEligibility(HeroController hero, bool available) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        if (pogo.Active && pogo.Attacked) pogo.DashWindow.ObserveAvailability(now, available);
        if (jumpDash.Active) jumpDash.DashWindow.ObserveAvailability(now, available);
        AdvancedTechniqueDetector.OnDashEligibility(now, available);
    }

    internal static void OnAttackEligibility(HeroController hero, bool available) {
        if (!CanObserve(hero)) return;
        var now = CoachTime.Now;
        if (needle.WaitingForAttack) needle.ObserveAvailability(now, available);
        AdvancedTechniqueDetector.OnAttackEligibility(now, available);
    }

    internal static void OnPogoEligibility(HeroController hero, bool available) {
        if (pogo.Active && !pogo.Attacked && CanObserve(hero))
            pogo.AttackWindow.ObserveAvailability(CoachTime.Now, available);
    }

    internal static void OnJumpEligibility(HeroController hero, bool available) {
        if (!CanObserve(hero)) return;
        PogoEndlagDetector.OnJumpEligibility(available);
        if (!CoyoteJumps.Value || coyote.LeftGroundAt is null || hero.cState.jumping || hero.cState.wallJumping
            || hero.cState.doubleJumping || hero.cState.downSpikeBouncing) return;
        coyote.ObserveEligibility(CoachTime.Now, available);
    }

    internal static void OnJumpInputCleared() {
        if (PhysicalJumpHeld is not null) return;
        jumpButton.IgnoreLogicalReset();
        if (step.Active) step.Inputs.OnLogicalReset();
    }

    internal static void OnActionsInputCleared() {
        OnJumpInputCleared();
        if (physicalDashHeld is null) dashButton.IgnoreLogicalReset();
        if (physicalAttackHeld is null) attackButton.IgnoreLogicalReset();
    }

    private static void ReportNeedleAttempt(CoachTime? swing) {
        const string id = "needle-reset";
        const string name = "Needle dash reset";
        NeedleTrace = "";
        if (!needle.WaitingForAttack) {
            CoachFeedback.Report(id, name, CoachVerdict.Missed,
                needle.RequestedOnGround ? "Jump before pressing Dash."
                    : needle.AirDashWasSpent ? "Land to refresh the air dash."
                    : "Press Dash after the needle swing starts.",
                compactMessage: needle.RequestedOnGround ? "Jump first"
                    : needle.AirDashWasSpent ? "Land first" : "Swing first");
            return;
        }

        if (swing is not { } executed || needle.DashToSwing(executed) is not { } interval) {
            bool grounded = needle.DashObserved && !needle.DashWasAirborne && !needle.ResetConfirmed;
            CoachFeedback.Report(id, name, needle.AttackRequested ? CoachVerdict.Missed : CoachVerdict.Almost,
                grounded ? "Jump before dashing." : needle.AttackRequested ? "Repress Attack after the dash." : "Attack again after the dash.",
                needle.ResetConfirmed ? $"Recovery reduced by {needle.RecoveryRemovedMs:0} ms" : null,
                compactMessage: grounded ? "Jump first" : "Attack again");
            return;
        }

        var elapsed = new CoachMeasurement(CoachMetric.DashToSwing, interval.Milliseconds);
        string timing = $"Dash to swing  {CoachFeedback.FormatInterval(interval)}";
        bool beatRecovery = needle.BeatRecovery(executed);
        bool confirmed = needle.ResetConfirmed || beatRecovery;
        string outcome = confirmed ? "Reset confirmed" : "Both swings registered";
        if (confirmed && needle.FollowUpDelay(executed) is { } delay) {
            var verdict = CoachFeedback.DelayVerdict(id, delay);
            bool good = verdict == CoachVerdict.Good;
            CoachFeedback.Report(id, name, verdict, good ? outcome : "Attack sooner after the dash.",
                CoachFeedback.FormatDelay("Attack", delay) + "\n" + timing,
                new CoachMeasurement(CoachMetric.FollowUp, delay.Milliseconds),
                good ? "Reset" : "Attack sooner", elapsed);
            return;
        }

        // A slash can bypass the normal attack gate. Its elapsed time is known,
        // but treating that entire interval as input lateness would penalize the dash.
        if (needle.ResetConfirmed) timing += $"\nRecovery reduced by {needle.RecoveryRemovedMs:0} ms";
        bool lateDash = !confirmed && needle.RecoveryAlreadyEnded;
        CoachFeedback.Report(id, name, beatRecovery ? CoachVerdict.Good : lateDash ? CoachVerdict.Almost : CoachVerdict.Observed,
            beatRecovery ? "Swung before recovery ended" : lateDash ? "Dash sooner after the first attack." : outcome,
            timing, elapsed, confirmed ? "Reset" : lateDash ? "Dash sooner" : "Both swings");
    }

    private static void CompletePogo(CoachTime now, CoachInterval? acceptedDelay = null) {
        var dashDelay = acceptedDelay ?? pogo.DashWindow.Complete(now);
        var attackDelay = pogo.AttackDelay;
        if (dashDelay is { } dash && attackDelay is { } attack) {
            var slower = dash.Milliseconds >= attack.Milliseconds ? dash : attack;
            var verdict = CoachFeedback.DelayVerdict("pogo-dash", slower);
            string correction = verdict == CoachVerdict.Good ? "Pogo dash chained"
                : dash.Milliseconds >= attack.Milliseconds ? "Repress Sprint sooner."
                : "Press Down and Attack sooner.";
            CoachFeedback.Report("pogo-dash", "Pogo dash", verdict, correction,
                $"{CoachFeedback.FormatDelay("Pogo", attack)}\n{CoachFeedback.FormatDelay("Dash", dash)}",
                new CoachMeasurement(CoachMetric.Dash, dash.Milliseconds),
                compactMessage: verdict == CoachVerdict.Good ? "Pogo dash"
                    : dash.Milliseconds >= attack.Milliseconds ? "Dash sooner" : "Attack sooner",
                secondaryMeasurement: new CoachMeasurement(CoachMetric.Attack, attack.Milliseconds));
        } else {
            CoachFeedback.Report("pogo-dash", "Pogo dash", CoachVerdict.Observed,
                "Pogo dash chained",
                dashDelay is { } observed ? CoachFeedback.FormatDelay("Dash", observed)
                    : "The earliest action opportunity was not observed",
                dashDelay is { } measuredDash ? new CoachMeasurement(CoachMetric.Dash, measuredDash.Milliseconds) : null,
                secondaryMeasurement: attackDelay is { } measuredAttack
                    ? new CoachMeasurement(CoachMetric.Attack, measuredAttack.Milliseconds) : null);
        }
        pogo = default;
    }

    private static void CompleteJumpDash(CoachTime now, CoachInterval? acceptedDelay) {
        CoachFeedback.ReportDelay("jump-dash", "Jump dash", acceptedDelay ?? jumpDash.DashWindow.Complete(now),
            "Jump dash confirmed", "Dash sooner.");
        jumpDash = default;
    }

    private static void CompleteCoyote(CoachTime now) {
        var delay = coyote.Complete(now);
        if (CoyoteJumps.Value && delay is { } departureDelay) {
            CoachFeedback.Report("coyote-jump", "Coyote jump", CoachVerdict.Good,
                "Coyote jump confirmed", $"Jumped {CoachFeedback.FormatInterval(departureDelay)} after leaving ground");
        }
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
        string correction = inputs.Repressed ? "Jump repressed"
            : inputs.Released ? "Repress and hold Jump."
            : inputs.HoldUncertain ? "Sprint jump observed" : "Jump held";
        string detail = $"Observed rise {step.PeakHeight - step.StartHeight:0.00} units";
        if (inputs.RepressDelay is { } repress) detail += $"\nRepress {CoachFeedback.FormatInterval(repress)} after release";
        if (!step.Buffered) detail += "\nThe jump buffer was not observed";
        if (inputs.HoldUncertain) detail += "\nA native input reset prevented a complete hold observation";
        var verdict = CoachVerdict.Observed;
        if (inputs.ReleasedInAnticipation && inputs.HoldBroken) {
            verdict = CoachVerdict.Almost;
            correction = "Keep Jump held after the repress.";
        } else if (inputs.ReleasedInAnticipation && !inputs.HoldUncertain && inputs.RepressDelay is not null
            && (PhysicalJumpHeld ?? hero.inputHandler.inputActions.Jump.IsPressed)) {
            verdict = inputs.RepressLateness is { } delay
                ? CoachFeedback.DelayVerdict("stepjump", delay) : CoachVerdict.Observed;
            correction = verdict == CoachVerdict.Almost ? "Repress Jump sooner after release." : "Peck release and hold confirmed";
        } else if (inputs.ReleasedInAnticipation && !inputs.Repressed) {
            verdict = CoachVerdict.Almost;
            correction = "Repress and hold Jump.";
        }
        CoachFeedback.Report(inputs.Released ? "stepjump" : "lazyman-jump", name, verdict, correction, detail,
            inputs.ReleasedInAnticipation && inputs.RepressLateness is { } lateness
                ? new CoachMeasurement(CoachMetric.Repress, lateness.Milliseconds) : null);
        step = default;
    }

    internal static void Reset() {
        jumpButton = default;
        dashButton = default;
        attackButton = default;
        sampledFrame = lastJumpFrame = lastDashFrame = lastShuttleFrame = -1;
        JumpPressedThisFrame = false;
        PhysicalJumpHeld = physicalDashHeld = physicalAttackHeld = null;
        dashPressedThisFrame = attackPressedThisFrame = false;
        wasGrounded = wasSprinting = groundJumpRequested = false;
        dashReleasedAt = jumpQueuedAt = landedAt = null;
        coyote = default;
        pendingPogoAttackDelay = pendingPogoDashDelay = pendingJumpDashDelay = null;
        pogo = default;
        jumpDash = default;
        lastSwingFrame = -1;
        wasSlashing = wasDashing = false;
        needle = default;
        step = default;
        AdvancedTechniqueDetector.Reset();
    }
}

[HarmonyPatch]
internal static class TechniqueCoachPatches {
    private readonly struct DashStart {
        internal DashStart(float cooldown, bool airborne) {
            Cooldown = cooldown;
            Airborne = airborne;
        }

        internal float Cooldown { get; }
        internal bool Airborne { get; }
    }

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

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroJump), new Type[] { })]
    private static void BeforeBasicJump(HeroController __instance) {
        try { TechniqueCoach.BeforeGroundJump(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnShuttleCockJump))]
    private static void BeforeSprintJump(HeroController __instance) {
        try { TechniqueCoach.BeforeGroundJump(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.LeftGround))]
    private static void LeftGround(HeroController __instance) {
        try { TechniqueCoach.OnLeftGround(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnHeroJumped))]
    private static void Jumped(HeroController __instance) {
        try { TechniqueCoach.OnJump(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.OnShuttleCockJump))]
    private static void SprintJumped(HeroController __instance) {
        try { TechniqueCoach.OnSprintJump(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void BeforeDownAttack(HeroController __instance) {
        try { TechniqueCoach.BeforeDownAttack(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownAttack))]
    private static void DownAttacked(HeroController __instance) {
        try {
            var state = __instance.cState;
            if (state.downSpikeAntic || state.downSpiking || state.downAttacking)
                TechniqueCoach.OnDownAttack(__instance);
        } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroDash))]
    private static void BeforeDash(HeroController __instance, out DashStart __state) {
        __state = new(__instance.attack_cooldown, !__instance.cState.onGround);
        try { TechniqueCoach.BeforeDash(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.HeroDash))]
    private static void Dashed(HeroController __instance, DashStart __state) {
        try {
            var started = __state;
            // The reset itself remains observable if the dash has already changed state.
            TechniqueCoach.OnCooldownReset(__instance, started.Cooldown, __instance.attack_cooldown);
            if (__instance.cState.dashing || __instance.cState.airDashing || __instance.cState.isSprinting) {
                TechniqueCoach.OnDash(__instance, started.Airborne, started.Cooldown);
            }
        } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Attack))]
    private static void BeforeAttack(HeroController __instance) {
        try { TechniqueCoach.BeforeAttack(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.Attack))]
    private static void Attacked(HeroController __instance, AttackDirection attackDir) {
        try {
            if (__instance.cState.attacking) TechniqueCoach.OnAttack(__instance, attackDir);
        } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NailSlash), nameof(NailSlash.PlaySlash))]
    private static void SlashPlayed(NailSlash __instance) {
        try { TechniqueCoach.OnNeedleSlash(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(NailAttackBase), nameof(NailAttackBase.OnPlaySlash))]
    private static void NeedleSlash(NailAttackBase __instance) {
        try { TechniqueCoach.OnNeedleSlash(__instance); } catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetAttacksDash))]
    private static void BeforeCooldownReset(HeroController __instance, out float __state) => __state = __instance.attack_cooldown;

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ResetAttacksDash))]
    private static void CooldownReset(HeroController __instance, float __state) =>
        TechniqueCoach.OnCooldownReset(__instance, __state, __instance.attack_cooldown);

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearJumpInputState))]
    private static void JumpInputCleared() => TechniqueCoach.OnJumpInputCleared();

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.ClearActionsInputState))]
    private static void ActionsInputCleared() => TechniqueCoach.OnActionsInputCleared();
}
