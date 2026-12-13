using System;
using BepInEx.Configuration;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using SpeedrunGym.Source;
using UnityEngine;

namespace SpeedrunGym.Coaching;

internal static class AdvancedTechniqueDetector {
    internal static ConfigEntry<bool> DashBinds = null!;
    internal static ConfigEntry<bool> DownDashGlides = null!;
    internal static ConfigEntry<bool> ClawlineChains = null!;
    internal static ConfigEntry<bool> ToolTransitions = null!;
    internal static ConfigEntry<bool> SpearCancels = null!;
    internal static ConfigEntry<bool> PogoDashSlashes = null!;
    internal static ConfigEntry<bool> DashAttackChains = null!;

    // These limits associate nearby actions. They are not optimal input windows.
    private const double ChainLifetimeMs = 1200;
    private const double LandingAssociationMs = 250;

    private static HeroController? owner;
    private static DamageEnemies? spearDamager;
    private static CoachTime? pogoContact;
    private static CoachTime? clawlineStart;
    private static CoachTime? clawlineDownDash;
    private static CoachTime? pogoDash;
    private static CoachTime? dashAttack;
    private static CoachTime? horizontalDash;
    private static CoachTime? lastLanding;
    private static CoachTime? lastTurn;
    private static CoachTime? brewStart;
    private static CoachTime? directionalSkillInput;
    private static ActionWindow pogoDashWindow;
    private static ActionWindow clawlineDashWindow;
    private static ActionWindow clawlineAttackWindow;
    private static ActionWindow pogoSlashWindow;
    private static ActionWindow dashAttackDashWindow;
    private static bool clawlineHit;
    private static bool pogoDashFacingRight;
    private static bool wasGrounded;
    private static bool wasBinding;
    private static bool brewWasAirborne;
    private static bool spearActive;
    private static bool spearFired;
    private static bool spearHitEnemy;
    private static bool spearWallCancelled;
    private static SpearContext spearContext;
    private static CoachTime spearStarted;
    private static CoachTime? spearAnchor;

    private enum SpearContext { None, Landing, Turn, Pogo, DashAttack }

    internal static void BindConfig(ConfigFile config) {
        DashBinds = config.Bind("Coaching - Movement", "Dash bind", false,
            "Coach an executed bind after a horizontal dash. Reports observed bind timing and movement.");
        DownDashGlides = config.Bind("Coaching - Movement", "Down dash glide", false,
            "Recognize a confirmed pogo hit followed by a downward dash. Glide distance is not graded.");
        ClawlineChains = config.Bind("Coaching - Movement", "Clawline chains", false,
            "Coach Clawline into dash, and Clawline into down dash and needle attack.");
        ToolTransitions = config.Bind("Coaching - Movement", "Brew movement", false,
            "Recognize Flea Brew used in the air. Room transition savings are not graded.");
        SpearCancels = config.Bind("Coaching - Combat", "Spear cancels", false,
            "Coach pogo and dash attack follow-ups, landing and turnaround casts, and confirmed wall cancels.");
        PogoDashSlashes = config.Bind("Coaching - Combat", "Pogo dash follow-ups", false,
            "Coach dashing during a pogo's protection and turning back into a needle attack.");
        DashAttackChains = config.Bind("Coaching - Combat", "Dash attack dashing", false,
            "Coach the next executed dash after a dash attack without penalizing accepted buffered inputs.");
        SawtoothDetector.BindConfig(config);
    }

    internal static void PreHeroUpdate(HeroController hero) {
        PrepareHero(hero);
        var now = CoachTime.Now;
        ExpireChains(now);

        if (pogoContact.HasValue)
            pogoDashWindow.Observe(now, hero.CanDash(), hero.dashQueuing);
        if (clawlineStart.HasValue)
            clawlineDashWindow.Observe(now, hero.CanDash(), hero.dashQueuing);
        if (clawlineDownDash.HasValue)
            clawlineAttackWindow.Observe(now, hero.CanAttack(), hero.attackQueuing);
        if (pogoDash.HasValue)
            pogoSlashWindow.Observe(now, hero.CanAttack(), hero.attackQueuing);
        if (dashAttack.HasValue)
            dashAttackDashWindow.Observe(now, hero.CanDash(), hero.dashQueuing);
        SawtoothDetector.PreHeroUpdate(hero);
    }

    internal static void LateUpdate(HeroController hero) {
        PrepareHero(hero);
        var now = CoachTime.Now;
        if (hero.cState.onGround && !wasGrounded) OnLanding(now);
        wasGrounded = hero.cState.onGround;

        if (hero.animCtrl.IsPlayingTurn()) lastTurn = now;
        if (DashBinds.Value && !hero.cState.onGround && hero.cState.isBinding && !wasBinding && horizontalDash.HasValue) {
            // Binding relinquishes input deliberately. Its actual state change is the
            // outcome; a held Cast button alone does not establish a bind.
            CoachFeedback.Report("dash-bind", "Dash bind", CoachVerdict.Observed,
                "Bind followed the air dash. Keep the forward drift.",
                $"Bind began {CoachFeedback.FormatInterval(now - horizontalDash.Value)} after the dash");
            horizontalDash = null;
        }
        wasBinding = hero.cState.isBinding;

        if (directionalSkillInput is { } directional && now.Frame > directional.Frame) {
            CoachFeedback.Report("spear-direction", "Spear input", CoachVerdict.Observed,
                "Up or Down selected a tool input. Release it before using Silkspear.");
            directionalSkillInput = null;
        }

        if (hero.cState.onGround) {
            horizontalDash = null;
            pogoContact = null;
            clawlineStart = null;
        }
        ExpireChains(now);
        SawtoothDetector.LateUpdate(hero);
    }

    internal static void OnDash(HeroController hero) {
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        var now = CoachTime.Now;

        if (ClawlineChains.Value && IsRecent(clawlineStart, now)) {
            CoachFeedback.ReportDelay("clawline-dash", "Clawline dash", clawlineDashWindow.Complete(now),
                clawlineHit && hero.cState.downspikeInvulnerabilitySteps > 0
                    ? "Dash began during the protection from the Clawline hit."
                    : "Dash followed Clawline.",
                "Buffer the dash while Clawline is finishing.");
            if (hero.dashingDown) {
                clawlineDownDash = now;
                clawlineAttackWindow.Begin(now, hero.CanAttack());
            }
            clawlineStart = null;
        } else if (IsRecent(pogoContact, now)) {
            if (hero.dashingDown && DownDashGlides.Value) {
                CoachFeedback.Report("down-dash-glide", "Down dash glide", CoachVerdict.Observed,
                    "The pogo hit led into a down dash. Keep the glide close to the ground.",
                    pogoDashWindow.Complete(now) is { } delay ? CoachFeedback.FormatDelay("Dash", delay) : null);
            } else if (!hero.dashingDown && PogoDashSlashes.Value) {
                bool protectedDash = hero.cState.downspikeInvulnerabilitySteps > 0;
                CoachFeedback.Report("pogo-dash-through", "Pogo dash through",
                    protectedDash ? CoachVerdict.Good : CoachVerdict.Almost,
                    protectedDash ? "Dash began during the protection from the pogo hit."
                        : "Pogo protection ended before the dash. Dash closer to the hit.");
                pogoDash = now;
                pogoDashFacingRight = hero.cState.facingRight;
                pogoSlashWindow.Begin(now, hero.CanAttack());
            }
            pogoContact = null;
        } else if (DashAttackChains.Value && IsRecent(dashAttack, now)) {
            CoachFeedback.ReportDelay("dash-attack-dash", "Dash attack dashing",
                dashAttackDashWindow.Complete(now), "Dash followed the dash attack.",
                "Release Sprint after the attack, then begin the next dash sooner.");
            dashAttack = null;
        }

        if (DashBinds.Value && !hero.cState.onGround && !hero.dashingDown) {
            horizontalDash = now;
        }
    }

    internal static void OnAttack(HeroController hero, AttackDirection direction) {
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        var now = CoachTime.Now;
        bool horizontal = direction is AttackDirection.normal;
        if (ClawlineChains.Value && horizontal && IsRecent(clawlineDownDash, now)) {
            CoachFeedback.ReportDelay("clawline-combo", "Clawline combo",
                clawlineAttackWindow.Complete(now), "Needle followed Clawline and the down dash.",
                "Buffer the needle attack as the down dash ends.");
            clawlineDownDash = null;
        }
        if (PogoDashSlashes.Value && horizontal && IsRecent(pogoDash, now)) {
            if (hero.cState.facingRight != pogoDashFacingRight) {
                CoachFeedback.ReportDelay("pogo-dash-slash", "Pogo dash slash", pogoSlashWindow.Complete(now),
                    "Turnaround needle followed the pogo and dash.",
                    "Turn back and buffer the needle attack as the dash ends.");
            }
            pogoDash = null;
        }
    }

    internal static void OnPogoContact(HeroController hero, bool harpoonRecoil) {
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        var now = CoachTime.Now;
        if (harpoonRecoil) {
            if (ClawlineChains.Value) {
                clawlineStart = now;
                clawlineHit = true;
                clawlineDashWindow.Begin(now, hero.CanDash());
            }
        } else if (DownDashGlides.Value || SpearCancels.Value || PogoDashSlashes.Value) {
            if (pogoContact?.Frame == now.Frame) return;
            pogoContact = now;
            pogoDashWindow.Begin(now, hero.CanDash());
        }
    }

    internal static void OnEnterState(Fsm fsm, FsmState state) {
        var hero = HeroController.UnsafeInstance;
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        SawtoothDetector.OnEnterState(fsm, state);
        var now = CoachTime.Now;

        if (fsm == hero.sprintFSM?.Fsm && state.Name == "Start Attack") {
            if (!DashAttackChains.Value && !SpearCancels.Value) return;
            dashAttack = now;
            dashAttackDashWindow.Begin(now, hero.CanDash());
        } else if (fsm == hero.harpoonDashFSM?.Fsm && ClawlineChains.Value) {
            if (state.Name == "Dash") {
                clawlineStart = now;
                clawlineHit = false;
                clawlineDashWindow.Begin(now, hero.CanDash());
            } else if (state.Name == "Enemy Bounce") clawlineHit = true;
        } else if (fsm == hero.silkSpecialFSM?.Fsm && SpearCancels.Value) {
            switch (state.Name) {
                case "N Throw Start":
                    BeginSpear(hero, now);
                    break;
                case "Start Throw":
                    spearFired = spearActive;
                    break;
                case "N Throw Recover":
                case "Special End":
                    FinishSpear();
                    break;
                case "Cancel All":
                    ClearSpear();
                    break;
            }
        } else if (fsm == hero.toolsFSM?.Fsm && ToolTransitions.Value) {
            if (state.Name == "Flea Brew Start") {
                brewStart = now;
                brewWasAirborne = !hero.cState.onGround;
            } else if (state.Name == "Flea Brew Burst" && brewStart.HasValue) {
                if (brewWasAirborne)
                    CoachFeedback.Report("brew-movement", "Brew movement", CoachVerdict.Observed,
                        "Brew completed in the air. Repress Sprint when control returns.",
                        "Room transition savings are not measured");
                brewStart = null;
            }
        }
    }

    internal static void OnSpearWallCancel(Fsm fsm) {
        var hero = owner;
        if (hero == null || !TechniqueCoach.CanObserve(hero) || !SpearCancels.Value || !spearActive || !spearFired
            || fsm != hero.silkSpecialFSM?.Fsm) return;
        // This callback is from the executed AnimatorPlay action. Entering the
        // preceding distance check alone would also include uncancelled wall hits.
        spearWallCancelled = true;
    }

    internal static void OnDirectionalToolInput(HeroController hero, bool reportFailure) {
        if (!TechniqueCoach.CanObserve(hero) || !SpearCancels.Value || !reportFailure) return;
        var input = hero.inputHandler.inputActions;
        if (!input.QuickCast.WasPressed || !input.Up.IsPressed && !input.Down.IsPressed) return;
        var now = CoachTime.Now;
        if (IsRecent(pogoContact, now) || IsRecent(dashAttack, now)) directionalSkillInput = now;
    }

    internal static void OnBackOnGround(HeroController hero, bool alreadyGrounded) {
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        if (!hero.cState.onGround || alreadyGrounded && wasGrounded) return;
        OnLanding(CoachTime.Now);
        wasGrounded = true;
    }

    internal static void Reset() {
        if (spearDamager != null) spearDamager.DamagedEnemy -= OnSpearHitEnemy;
        owner = null;
        spearDamager = null;
        pogoContact = clawlineStart = clawlineDownDash = pogoDash = dashAttack = horizontalDash = null;
        lastLanding = lastTurn = brewStart = directionalSkillInput = null;
        pogoDashWindow = clawlineDashWindow = clawlineAttackWindow = default;
        pogoSlashWindow = dashAttackDashWindow = default;
        wasGrounded = wasBinding = brewWasAirborne = clawlineHit = false;
        ClearSpear();
        SawtoothDetector.Reset();
    }

    private static void PrepareHero(HeroController hero) {
        if (owner == hero) return;
        Reset();
        owner = hero;
        wasGrounded = hero.cState.onGround;
        wasBinding = hero.cState.isBinding;
    }

    private static void BeginSpear(HeroController hero, CoachTime now) {
        ClearSpear();
        directionalSkillInput = null;
        spearActive = true;
        spearStarted = now;
        if (IsRecent(pogoContact, now)) {
            spearContext = SpearContext.Pogo;
            spearAnchor = pogoContact;
            pogoContact = null;
        } else if (IsRecent(dashAttack, now)) {
            spearContext = SpearContext.DashAttack;
            spearAnchor = dashAttack;
            dashAttack = null;
        } else if (hero.animCtrl.IsPlayingTurn()) {
            spearContext = SpearContext.Turn;
            spearAnchor = lastTurn;
        } else if (lastLanding is { } landed && (now - landed).Milliseconds <= LandingAssociationMs) {
            spearContext = SpearContext.Landing;
            spearAnchor = landed;
        }

        if (spearDamager != null) return;
        var damageObject = hero.silkSpecialFSM?.FsmVariables.FindFsmGameObject("Needle Damage")?.Value;
        if (damageObject == null || !damageObject.TryGetComponent<DamageEnemies>(out var damager)) return;
        spearDamager = damager;
        spearDamager.DamagedEnemy += OnSpearHitEnemy;
    }

    private static void OnLanding(CoachTime now) {
        lastLanding = now;
        horizontalDash = null;
        pogoContact = null;
        clawlineStart = null;
        if (spearActive && !spearFired && spearContext == SpearContext.None
            && (now - spearStarted).Milliseconds <= LandingAssociationMs) {
            spearContext = SpearContext.Landing;
            spearAnchor = now;
        }
    }

    private static void OnSpearHitEnemy() {
        if (spearActive && spearFired) spearHitEnemy = true;
    }

    private static void FinishSpear() {
        if (!spearActive) return;
        if (!spearFired) {
            if (spearContext != SpearContext.None)
                CoachFeedback.Report("spear-cancel", "Spear cancel", CoachVerdict.Missed,
                    "The cast ended before the spear was released.");
        } else if (spearWallCancelled) {
            CoachFeedback.Report("wall-spear", "Wall-cancel spear",
                spearHitEnemy ? CoachVerdict.Good : CoachVerdict.Almost,
                spearHitEnemy ? "The spear damaged a target and the wall shortened its return."
                    : "The wall shortened the return. No target damage was recorded.");
        } else {
            switch (spearContext) {
                case SpearContext.Pogo:
                    CoachFeedback.Report("pogo-spear", "Pogo spear", CoachVerdict.Observed,
                        "Spear followed the pogo hit. Release Up and Down before the cast.",
                        SpearFollowUpDetail("pogo hit"));
                    break;
                case SpearContext.DashAttack:
                    CoachFeedback.Report("dash-attack-spear", "Dash attack spear", CoachVerdict.Observed,
                        "Spear followed the dash attack. Keep Up and Down released for the cast.",
                        SpearFollowUpDetail("dash attack"));
                    break;
                case SpearContext.Turn:
                    CoachFeedback.Report("turnaround-spear", "Turnaround spear", CoachVerdict.Observed,
                        "The cast began during the turn. Animation savings are not graded.");
                    break;
                case SpearContext.Landing:
                    var offset = spearAnchor is { } landing ? spearStarted - landing : default;
                    string timing = offset.Frames == 0 ? "Cast and landing were observed in the same update"
                        : $"Cast began {CoachFeedback.FormatInterval(offset)} {(offset.Milliseconds < 0 ? "before" : "after")} landing";
                    CoachFeedback.Report("landing-spear", "Landing spear", CoachVerdict.Observed,
                        "The cast began near landing. Animation savings are not graded.", timing);
                    break;
            }
        }
        ClearSpear();
    }

    private static void ClearSpear() {
        spearActive = spearFired = spearHitEnemy = spearWallCancelled = false;
        spearContext = SpearContext.None;
        spearAnchor = null;
    }

    private static string? SpearFollowUpDetail(string action) => spearAnchor is { } anchor
        ? $"Cast began {CoachFeedback.FormatInterval(spearStarted - anchor)} after the {action}" : null;

    private static bool IsRecent(CoachTime? start, CoachTime now) =>
        start is { } value && (now - value).Milliseconds is >= 0 and <= ChainLifetimeMs;

    private static void ExpireChains(CoachTime now) {
        if (!IsRecent(pogoContact, now)) pogoContact = null;
        if (!IsRecent(clawlineStart, now)) clawlineStart = null;
        if (!IsRecent(clawlineDownDash, now)) clawlineDownDash = null;
        if (!IsRecent(pogoDash, now)) pogoDash = null;
        if (!IsRecent(dashAttack, now)) dashAttack = null;
        if (!IsRecent(horizontalDash, now)) horizontalDash = null;
        if (!IsRecent(brewStart, now)) brewStart = null;
    }
}

[HarmonyPatch]
internal static class AdvancedTechniquePatches {
    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownspikeBounce))]
    private static void PogoContact(HeroController __instance, bool harpoonRecoil) {
        try { AdvancedTechniqueDetector.OnPogoContact(__instance, harpoonRecoil); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownspikeBounceShort))]
    private static void ShortPogoContact(HeroController __instance, bool harpoonRecoil) {
        try { AdvancedTechniqueDetector.OnPogoContact(__instance, harpoonRecoil); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.DownspikeBounceSlightlyShort))]
    private static void SlightlyShortPogoContact(HeroController __instance, bool harpoonRecoil) {
        try { AdvancedTechniqueDetector.OnPogoContact(__instance, harpoonRecoil); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.GetWillThrowTool))]
    private static void DirectionalToolInput(HeroController __instance, bool reportFailure) {
        try { AdvancedTechniqueDetector.OnDirectionalToolInput(__instance, reportFailure); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPrefix, HarmonyPatch(typeof(HeroController), nameof(HeroController.BackOnGround))]
    private static void BeforeLanding(HeroController __instance, out bool __state) => __state = __instance.cState.onGround;

    [HarmonyPostfix, HarmonyPatch(typeof(HeroController), nameof(HeroController.BackOnGround))]
    private static void Landed(HeroController __instance, bool __state) {
        try { AdvancedTechniqueDetector.OnBackOnGround(__instance, __state); }
        catch (Exception e) { Log.Error(e); }
    }

    [HarmonyPostfix, HarmonyPatch(typeof(AnimatorPlay), nameof(AnimatorPlay.OnEnter))]
    private static void WallCancel(AnimatorPlay __instance) {
        try {
            if (__instance.State.Name == "Needle Thunk Cancel?" && __instance.stateName.Value == "Thunk")
                AdvancedTechniqueDetector.OnSpearWallCancel(__instance.Fsm);
        } catch (Exception e) { Log.Error(e); }
    }
}
