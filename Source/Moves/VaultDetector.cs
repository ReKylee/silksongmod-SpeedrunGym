using System;
using BepInEx.Configuration;
using HutongGames.PlayMaker;
using SpeedrunGym.Coaching;
using UnityEngine;

namespace SpeedrunGym.Source.Moves;

// Sprint's native bump check confirms a vault opportunity. Geometry probes explain
// missed ledges without duplicating the character's movement or collision state.
internal static class VaultDetector {
    private const string DashedState = "Dashed";
    private const string DashToVaultState = "Dash To Vault";
    private const string VaultState = "Vault!";
    private const string MantleIdleState = "Idle";

    private const int WallLayerMask = 8448; // Terrain + layer 13, as in CharacterBumpCheck and the High Wall ray
    private const float HighWallRayLength = 1f;
    private const float LookAhead = 3f;
    private const float ProfileStep = 0.05f;
    private const float Epsilon = 0.01f;

    internal static ConfigEntry<bool> enabled = null!;

    private enum MissKind { OutOfReach, TooLow, TooHigh, Wall, Blocked }

    private readonly struct Miss {
        internal Miss(MissKind kind, float distance = 0, bool preDash = false, bool overhang = false, string? reason = null) {
            Kind = kind;
            Distance = distance;
            PreDash = preDash;
            Overhang = overhang;
            Reason = reason;
        }

        internal MissKind Kind { get; }
        internal float Distance { get; }
        internal bool PreDash { get; }
        internal bool Overhang { get; }
        internal string? Reason { get; }
    }

    private static bool dashing;
    private static Miss? lastMiss; // why the last check BoolTestMulti saw didn't vault
    private static (bool HitWall, Miss? Miss)? uncheckedBump; // latest bump check, not yet seen by BoolTestMulti
    // Set when VAULT fires, measured once Vault! has lifted the hero
    private static (Vector2 LedgeFace, float FeetBelowPivot)? pendingVault;

    internal static void BindConfig(ConfigFile config) {
        enabled = config.Bind("Coaching - Movement", "Dash vaults", false,
            "Explain vault timing and ledge clearance using the native sprint bump check.");
    }

    internal static void Reset() {
        dashing = false;
        lastMiss = null;
        uncheckedBump = null;
        pendingVault = null;
    }

    // Postfix of the Dashed state's HeroCheckForBumpV2, so the geometry is the hero's at the moment of the check.
    internal static void OnBumpCheck(HeroController hero, bool hitWall) {
        if (!enabled.Value || !dashing || !TechniqueCoach.CanObserve(hero)) return;

        var miss = Analyze(hero, hitWall);
        uncheckedBump = (hitWall, miss);
    }

    internal static void OnEnterState(Fsm fsm, FsmState state) {
        if (!enabled.Value || !CoachFeedback.Enabled.Value) return;

        var hero = HeroController.UnsafeInstance;
        if (!hero || !hero.sprintFSM || hero.sprintFSM.Fsm != fsm) return;
        if (!TechniqueCoach.CanObserve(hero)) {
            Reset();
            return;
        }

        // ActiveState already is the entered state here
        bool wasDashing = dashing;
        if (state.Name == DashedState) {
            Reset();
            dashing = true;
        }
        else if (wasDashing && state.Name == DashToVaultState) {
            Reset();
            if (FindLedgeFace(hero) is { } face)
                pendingVault = (face, hero.transform.position.y - hero.Bounds.min.y);
            else
                Report(CoachVerdict.Observed, "Vault started, but the ledge clearance could not be measured.");
        }
        else if (wasDashing) {
            bool mantled = hero.mantleFSM.ActiveStateName != MantleIdleState;
            if (mantled && lastMiss is { Kind: MissKind.OutOfReach, PreDash: true, Distance: var distance }) {
                Report(CoachVerdict.Missed, "Start the dash earlier so the vault check reaches the ledge.",
                    $"The first check fell short by about {distance:0.00} units");
            }
            else if (lastMiss is { Kind: not MissKind.Wall } miss) {
                ReportMiss(miss);
            }
            Reset();
        }
    }

    // After the FSM's Update, i.e. with the values this frame's BoolTestMulti saw (a VAULT already left Dashed).
    internal static void LateUpdate() {
        if (!enabled.Value || !CoachFeedback.Enabled.Value) return;

        var hero = HeroController.UnsafeInstance;
        if (!hero || !hero.sprintFSM || !TechniqueCoach.CanObserve(hero)) {
            Reset();
            return;
        }

        if (pendingVault is var (ledgeFace, feetBelowPivot)) {
            pendingVault = null;
            if (hero.sprintFSM.ActiveStateName != VaultState) {
                return;
            }

            // Collider bounds lag behind Vault!'s Translate until the next physics sync
            float feet = hero.transform.position.y - feetBelowPivot;
            if (LedgeTop(ledgeFace, hero.cState.facingRight) is not { } top) {
                Report(CoachVerdict.Observed, "Vault started, but the ledge top could not be measured.");
                return;
            }
            float margin = feet - top;
            if (margin >= 0) Report(CoachVerdict.Good, "The vault lift cleared the ledge.", $"Feet cleared the top by {margin:0.00} units");
            else Report(CoachVerdict.Almost, "The vault started too low. Approach this ledge from slightly higher.",
                $"Feet ended {-margin:0.00} units below the top");
            return;
        }

        if (hero.sprintFSM.ActiveStateName != DashedState || uncheckedBump is not var (hitWall, miss)) return;
        uncheckedBump = null;

        var vars = hero.sprintFSM.FsmVariables;
        if (!hitWall) {
            lastMiss = miss;
        }
        else if (Bool(vars, "Is Clamber Blocked")) {
            lastMiss = new Miss(MissKind.Blocked, reason: "Vaulting is blocked in this area.");
        }
        else if (Bool(vars, "On Conveyor")) {
            lastMiss = new Miss(MissKind.Blocked, reason: "This conveyor prevents the vault.");
        }
        else if (Bool(vars, "High Wall")) {
            lastMiss = miss ?? new Miss(MissKind.Blocked, reason: "An obstacle blocks the vault at body height.");
        }
        else {
            lastMiss = null;
        }
    }

    // Why this check doesn't vault, as what the player would have to change; null if it vaults or there's no ledge ahead.
    private static Miss? Analyze(HeroController hero, bool hitWall) {
        bool right = hero.cState.facingRight;
        var dir = right ? Vector2.right : Vector2.left;
        var bounds = hero.Bounds;
        float originX = right ? bounds.max.x - 0.1f : bounds.min.x + 0.1f;
        float reach = 0.1f + 0.03f + Mathf.Abs(hero.rb2d.linearVelocity.x * Time.deltaTime);
        float vaultRayY = bounds.min.y + 0.2f;
        float pivotY = hero.transform.position.y;

        // The closest point ahead over the body's height
        (float Distance, float Y)? front = null;
        for (float y = bounds.min.y + Epsilon; y <= bounds.max.y - Epsilon; y += ProfileStep) {
            if (!Helper.IsRayHittingNoTriggers(new Vector2(originX, y), dir, reach + LookAhead, WallLayerMask, out var hit)) continue;
            if (front is not { } f || hit.distance < f.Distance - Epsilon) front = (hit.distance, y);
        }
        if (front is not var (frontDistance, frontY)) return null;

        if (LedgeTop(new Vector2(originX + dir.x * frontDistance, frontY), right) is not { } top || top > bounds.max.y) {
            return new Miss(MissKind.Wall);
        }
        if (top > pivotY) return new Miss(MissKind.TooLow, top - pivotY);
        if (hitWall) return null;
        if (top < vaultRayY) return new Miss(MissKind.TooHigh, vaultRayY - top);

        bool vaultRayHits = Helper.IsRayHittingNoTriggers(new Vector2(originX, vaultRayY), dir, reach + LookAhead, WallLayerMask, out var vaultHit);
        if (!vaultRayHits || vaultHit.distance > frontDistance + Epsilon) {
            // The lowest height at which the face is as close as its front
            float lowestFrontY = frontY;
            for (float y = vaultRayY; y < frontY; y += ProfileStep) {
                if (Helper.IsRayHittingNoTriggers(new Vector2(originX, y), dir, reach + LookAhead, WallLayerMask, out var hit)
                    && hit.distance <= frontDistance + Epsilon) {
                    lowestFrontY = y;
                    break;
                }
            }
            return new Miss(MissKind.TooLow, lowestFrontY - vaultRayY, overhang: true);
        }

        bool preDash = Mathf.Abs(hero.rb2d.linearVelocity.x) < hero.DASH_SPEED - Epsilon;
        if (vaultHit.distance <= reach + Epsilon)
            return new Miss(MissKind.Blocked, reason: "The native vault check did not accept this ledge.");
        return new Miss(MissKind.OutOfReach, vaultHit.distance - reach, preDash);
    }

    private static void ReportMiss(Miss miss) {
        string correction = miss.Kind switch {
            MissKind.OutOfReach => "Dash closer to the ledge so the vault check reaches it.",
            MissKind.TooLow when miss.Overhang => "Approach higher to clear the overhang before vaulting.",
            MissKind.TooLow => "Approach the ledge from slightly higher.",
            MissKind.TooHigh => "Approach lower so the vault check meets the ledge face.",
            MissKind.Blocked => miss.Reason ?? "The vault is blocked here.",
            _ => "This face is too tall to vault.",
        };
        string? detail = miss.Kind == MissKind.Blocked ? null : $"Measured gap {miss.Distance:0.00} units";
        Report(miss.Kind == MissKind.Blocked ? CoachVerdict.Observed : CoachVerdict.Missed, correction, detail);
    }

    // Where the vault ray, which just fired VAULT, hits the ledge face.
    private static Vector2? FindLedgeFace(HeroController hero) {
        bool right = hero.cState.facingRight;
        var bounds = hero.Bounds;
        var vaultRayOrigin = new Vector2(right ? bounds.max.x - 0.1f : bounds.min.x + 0.1f, bounds.min.y + 0.2f);
        if (!Helper.IsRayHittingNoTriggers(vaultRayOrigin, right ? Vector2.right : Vector2.left, LookAhead, WallLayerMask, out var hit)) {
            return null;
        }
        return hit.point;
    }

    private static readonly RaycastHit2D[] topHits = new RaycastHit2D[16];

    // The lowest upward-facing surface above a face point, just behind it; null if there's none within reach (a wall).
    // Taking every hit instead of the first copes with a probe starting inside a ceiling.
    private static float? LedgeTop(Vector2 facePoint, bool facingRight) {
        var probe = new Vector2(facePoint.x + (facingRight ? 0.05f : -0.05f), facePoint.y + 2 * LookAhead);
        var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = WallLayerMask };
        int count = Physics2D.Raycast(probe, Vector2.down, filter, topHits, 2 * LookAhead + Epsilon);
        // A full buffer may omit the ledge top. Do not grade clearance from a partial result.
        if (count == topHits.Length) return null;

        float? top = null;
        for (int i = 0; i < count; i++) {
            var hit = topHits[i];
            if (hit.distance <= 0f || hit.normal.y <= 0.5f || hit.point.y < facePoint.y - Epsilon) continue;
            if (top is not { } t || hit.point.y < t) top = hit.point.y;
        }
        return top;
    }

    private static bool Bool(FsmVariables vars, string name) =>
        (vars.FindFsmBool(name) ?? throw new InvalidOperationException($"Sprint FSM has no bool '{name}'")).Value;

    private static void Report(CoachVerdict verdict, string correction, string? detail = null) =>
        CoachFeedback.Report("vault", "Dash vault", verdict, correction, detail);

}

[HarmonyLib.HarmonyPatch]
internal static class VaultPatches {
    // HeroController.Dash() runs its own CheckForBump, but only this action's result reaches the Sprint FSM
    [HarmonyLib.HarmonyPostfix]
    [HarmonyLib.HarmonyPatch(typeof(HutongGames.PlayMaker.Actions.HeroCheckForBumpV2), "DoAction")]
#pragma warning disable HARMONIZE001
    private static void HeroCheckForBump(HutongGames.PlayMaker.Actions.HeroCheckForBumpV2 __instance) {
#pragma warning restore HARMONIZE001
        try {
            var hero = HeroController.UnsafeInstance;
            if (!hero || !hero.sprintFSM || __instance.Fsm != hero.sprintFSM.Fsm || __instance.State.Name != "Dashed") return;
            VaultDetector.OnBumpCheck(hero, __instance.StoreHitWall.Value);
        } catch (Exception e) {
            Log.Error(e);
        }
    }
}
