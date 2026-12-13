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
    internal static bool ClawlineChains => TechniqueCatalog.IsEnabled("clawline-dash") || TechniqueCatalog.IsEnabled("clawline-combo");
    internal static ConfigEntry<bool> ToolTransitions = null!;
    internal static bool SpearCancels => TechniqueCatalog.IsEnabled("landing-spear") || TechniqueCatalog.IsEnabled("turnaround-spear")
        || TechniqueCatalog.IsEnabled("wall-spear") || TechniqueCatalog.IsEnabled("pogo-spear")
        || TechniqueCatalog.IsEnabled("dash-attack-spear") || TechniqueCatalog.IsEnabled("spear-cancel")
        || TechniqueCatalog.IsEnabled("spear-direction");
    internal static bool PogoDashSlashes => TechniqueCatalog.IsEnabled("pogo-dash-through") || TechniqueCatalog.IsEnabled("pogo-dash-slash");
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
    private static ActionWindow clawlineDashWindow;
    private static ActionWindow clawlineAttackWindow;
    private static ActionWindow pogoSlashWindow;
    private static ActionWindow dashAttackDashWindow;
    private static CoachInterval? acceptedClawlineDashDelay;
    private static CoachInterval? acceptedDashAttackDelay;
    private static CoachInterval? acceptedClawlineAttackDelay;
    private static CoachInterval? acceptedPogoSlashDelay;
    private static bool attackFacingRight;
    private static bool clawlineHit;
    private static bool pogoHadProtection;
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
        DashBinds = TechniqueCatalog.Get("dash-bind").Enabled;
        DownDashGlides = TechniqueCatalog.Get("down-dash-glide").Enabled;
        ToolTransitions = TechniqueCatalog.Get("brew-movement").Enabled;
        DashAttackChains = TechniqueCatalog.Get("dash-attack-dash").Enabled;
        SawtoothDetector.BindConfig(config);
    }

    internal static void PreHeroUpdate(HeroController hero) {
        PrepareHero(hero);
        var now = CoachTime.Now;
        ExpireChains(now);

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
                "Air bind confirmed",
                $"Bind began {CoachFeedback.FormatInterval(now - horizontalDash.Value)} after the dash");
            horizontalDash = null;
        }
        wasBinding = hero.cState.isBinding;

        if (directionalSkillInput is { } directional && now.Frame > directional.Frame) {
            CoachFeedback.Report("spear-direction", "Spear input", CoachVerdict.Observed,
                "Release Up and Down before spearing.");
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

    internal static void BeforeDash(HeroController hero, CoachTime now) {
        PrepareHero(hero);
        acceptedClawlineDashDelay = clawlineStart.HasValue ? clawlineDashWindow.Complete(now) : null;
        acceptedDashAttackDelay = dashAttack.HasValue ? dashAttackDashWindow.Complete(now) : null;
    }

    internal static void OnDash(HeroController hero) {
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        var now = CoachTime.Now;

        if (ClawlineChains && IsRecent(clawlineStart, now)) {
            CoachFeedback.ReportDelay("clawline-dash", "Clawline dash", acceptedClawlineDashDelay ?? clawlineDashWindow.Complete(now),
                clawlineHit && hero.cState.downspikeInvulnerabilitySteps > 0
                    ? "Protected Clawline dash"
                    : "Clawline dash confirmed",
                "Dash sooner after Clawline.");
            if (hero.dashingDown) {
                clawlineDownDash = now;
                clawlineAttackWindow.Begin(now, hero.CanAttack());
            } else {
                CoachFeedback.Report("clawline-combo", "Clawline combo", CoachVerdict.Almost,
                    "Dash downward after Clawline.");
            }
            clawlineStart = null;
        } else if (pogoContact is { } contact && IsRecent(contact, now)) {
            if (hero.dashingDown && DownDashGlides.Value) {
                CoachFeedback.Report("down-dash-glide", "Down dash glide", CoachVerdict.Observed,
                    "Down dash after pogo",
                    $"Dash followed the hit after {CoachFeedback.FormatInterval(now - contact)}");
            } else if (!hero.dashingDown && PogoDashSlashes) {
                bool protectedDash = hero.cState.downspikeInvulnerabilitySteps > 0;
                CoachFeedback.Report("pogo-dash-through", "Pogo dash through",
                    protectedDash ? CoachVerdict.Good : pogoHadProtection ? CoachVerdict.Almost : CoachVerdict.Observed,
                    protectedDash ? "Protected dash confirmed"
                        : pogoHadProtection ? "Dash sooner after the hit." : "Dash after pogo",
                    pogoHadProtection || protectedDash ? null : "No enemy-hit protection was observed");
                pogoDash = now;
                pogoDashFacingRight = hero.cState.facingRight;
                pogoSlashWindow.Begin(now, hero.CanAttack());
            }
            pogoContact = null;
        } else if (DashAttackChains.Value && IsRecent(dashAttack, now)) {
            CoachFeedback.ReportDelay("dash-attack-dash", "Dash attack dashing",
                acceptedDashAttackDelay ?? dashAttackDashWindow.Complete(now), "Dash attack chained",
                "Release and repress Sprint sooner.");
            dashAttack = null;
        }

        if (DashBinds.Value && !hero.cState.onGround && !hero.dashingDown) {
            horizontalDash = now;
        }
        acceptedClawlineDashDelay = acceptedDashAttackDelay = null;
    }

    internal static void BeforeAttack(HeroController hero, CoachTime now) {
        PrepareHero(hero);
        acceptedClawlineAttackDelay = clawlineDownDash.HasValue ? clawlineAttackWindow.Complete(now) : null;
        acceptedPogoSlashDelay = pogoDash.HasValue ? pogoSlashWindow.Complete(now) : null;
        attackFacingRight = hero.cState.facingRight;
    }

    internal static void OnAttack(HeroController hero, AttackDirection direction, CoachTime now) {
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        bool horizontal = direction is AttackDirection.normal;
        if (ClawlineChains && IsRecent(clawlineDownDash, now)) {
            if (horizontal)
                CoachFeedback.ReportDelay("clawline-combo", "Clawline combo",
                    acceptedClawlineAttackDelay ?? clawlineAttackWindow.Complete(now), "Clawline combo confirmed",
                    "Attack sooner after the down dash.");
            else
                CoachFeedback.Report("clawline-combo", "Clawline combo", CoachVerdict.Almost,
                    "Attack horizontally after the down dash.");
            clawlineDownDash = null;
        }
        if (PogoDashSlashes && IsRecent(pogoDash, now)) {
            if (horizontal && attackFacingRight != pogoDashFacingRight) {
                CoachFeedback.ReportDelay("pogo-dash-slash", "Pogo dash slash",
                    acceptedPogoSlashDelay ?? pogoSlashWindow.Complete(now),
                    "Turnaround slash confirmed",
                    "Turn back and attack sooner.");
            } else {
                CoachFeedback.Report("pogo-dash-slash", "Pogo dash slash", CoachVerdict.Almost,
                    "Turn back and attack horizontally.");
            }
            pogoDash = null;
        }
        acceptedClawlineAttackDelay = acceptedPogoSlashDelay = null;
    }

    internal static void OnPogoContact(HeroController hero, bool harpoonRecoil) {
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        var now = CoachTime.Now;
        if (harpoonRecoil) {
            if (ClawlineChains) {
                clawlineStart = now;
                clawlineHit = true;
                clawlineDashWindow.Begin(now, hero.CanDash());
            }
        } else if (DownDashGlides.Value || SpearCancels || PogoDashSlashes) {
            if (pogoContact?.Frame == now.Frame) return;
            pogoContact = now;
            pogoHadProtection = hero.cState.downspikeInvulnerabilitySteps > 0;
        }
    }

    internal static void OnEnterState(Fsm fsm, FsmState state) {
        var hero = HeroController.UnsafeInstance;
        if (!TechniqueCoach.CanObserve(hero)) return;
        PrepareHero(hero);
        SawtoothDetector.OnEnterState(fsm, state);
        var now = CoachTime.Now;

        if (fsm == hero.sprintFSM?.Fsm && state.Name == "Start Attack") {
            if (!DashAttackChains.Value && !SpearCancels) return;
            dashAttack = now;
            dashAttackDashWindow.Begin(now, hero.CanDash());
        } else if (fsm == hero.harpoonDashFSM?.Fsm && ClawlineChains) {
            if (state.Name == "Dash") {
                clawlineStart = now;
                clawlineHit = false;
                clawlineDashWindow.Begin(now, hero.CanDash());
            } else if (state.Name == "Enemy Bounce") clawlineHit = true;
        } else if (fsm == hero.silkSpecialFSM?.Fsm && SpearCancels) {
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
                        "Airborne brew completed",
                        "Room transition savings are not measured");
                brewStart = null;
            }
        }
    }

    internal static void OnSpearWallCancel(Fsm fsm) {
        var hero = owner;
        if (hero == null || !TechniqueCoach.CanObserve(hero) || !SpearCancels || !spearActive || !spearFired
            || fsm != hero.silkSpecialFSM?.Fsm) return;
        // This callback is from the executed AnimatorPlay action. Entering the
        // preceding distance check alone would also include uncancelled wall hits.
        spearWallCancelled = true;
    }

    internal static void OnDirectionalToolInput(HeroController hero, bool reportFailure) {
        if (!TechniqueCoach.CanObserve(hero) || !SpearCancels || !reportFailure) return;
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
        clawlineDashWindow = clawlineAttackWindow = default;
        pogoSlashWindow = dashAttackDashWindow = default;
        acceptedClawlineDashDelay = acceptedDashAttackDelay = null;
        acceptedClawlineAttackDelay = acceptedPogoSlashDelay = null;
        wasGrounded = wasBinding = brewWasAirborne = clawlineHit = pogoHadProtection = false;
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

    internal static void OnDashEligibility(CoachTime now, bool available) {
        if (clawlineStart.HasValue) clawlineDashWindow.ObserveAvailability(now, available);
        if (dashAttack.HasValue) dashAttackDashWindow.ObserveAvailability(now, available);
    }

    internal static void OnAttackEligibility(CoachTime now, bool available) {
        if (clawlineDownDash.HasValue) clawlineAttackWindow.ObserveAvailability(now, available);
        if (pogoDash.HasValue) pogoSlashWindow.ObserveAvailability(now, available);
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
            string id = spearContext switch {
                SpearContext.Pogo => "pogo-spear",
                SpearContext.DashAttack => "dash-attack-spear",
                SpearContext.Turn => "turnaround-spear",
                SpearContext.Landing => "landing-spear",
                _ => "spear-cancel",
            };
            ReportSpear(id, "Silkspear", CoachVerdict.Missed, "Let the spear release before cancelling.");
        } else if (spearWallCancelled) {
            ReportSpear("wall-spear", "Wall-cancel spear",
                spearHitEnemy ? CoachVerdict.Good : CoachVerdict.Almost,
                spearHitEnemy ? "Wall cancel confirmed" : "Line up a target before the wall.");
        } else {
            switch (spearContext) {
                case SpearContext.Pogo:
                    ReportSpear("pogo-spear", "Pogo spear", CoachVerdict.Observed,
                        "Pogo spear executed",
                        SpearFollowUpDetail("pogo hit"));
                    break;
                case SpearContext.DashAttack:
                    ReportSpear("dash-attack-spear", "Dash attack spear", CoachVerdict.Observed,
                        "Dash attack spear executed",
                        SpearFollowUpDetail("dash attack"));
                    break;
                case SpearContext.Turn:
                    ReportSpear("turnaround-spear", "Turnaround spear", CoachVerdict.Observed,
                        "Spear cast during the turn", "Animation savings are not measured");
                    break;
                case SpearContext.Landing:
                    var offset = spearAnchor is { } landing ? spearStarted - landing : default;
                    string timing = offset.Frames == 0 ? "Cast and landing were observed in the same update"
                        : $"Cast began {CoachFeedback.FormatInterval(offset)} {(offset.Milliseconds < 0 ? "before" : "after")} landing";
                    ReportSpear("landing-spear", "Landing spear", CoachVerdict.Observed,
                        "Spear cast near landing", timing);
                    break;
                case SpearContext.None:
                    ReportSpear("spear-cancel", "Silkspear", CoachVerdict.Observed,
                        "Spear released");
                    break;
            }
        }
        ClearSpear();
    }

    private static void ReportSpear(string id, string name, CoachVerdict verdict, string correction, string? detail = null) {
        if (!TechniqueCatalog.IsEnabled(id)) {
            id = "spear-cancel";
            name = "Silkspear";
        }
        CoachFeedback.Report(id, name, verdict, correction, detail);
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
