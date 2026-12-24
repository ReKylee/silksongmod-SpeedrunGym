using System;
using System.Collections.Generic;

namespace SpeedrunGym.Techniques;

internal enum Technique {
    NeutralPogo, JumpDash, PogoDash, TransitionDash, CoyoteJump, LazymanJump,
    StepJump, WallJump, Vault, DashBind, DownDashGlide, ClawlineDash,
    PogoDashThrough, DashAttackDash, BrewMovement, NeedleReset, DashSlashReset, TripleHit,
    PogoDashSlash, ClawlineCombo, Silkspear, LandingSpear, TurnaroundSpear, WallSpear,
    DashAttackSpear, PogoSpear, SawtoothFloat, SawtoothDoubleJump, SawtoothPogo, SawtoothTurnaround,
    SawtoothRetrigger, SprintJump, WallCling, JumpRepress, SilkCapacity, SpearDirection,
}

internal static class Catalog {
    internal static IReadOnlyList<Definition> All { get; } = Array.AsReadOnly<Definition>([
        .. MovementEntries.Items,
        .. CombatEntries.Items,
        .. InputTimingEntries.Items
    ]);

    private static readonly Definition[] byKey = Index();

    private static Definition[] Index() {
        var items = new Definition[All.Count];
        foreach (var entry in All) items[(int)entry.Key] = entry;
        return items;
    }

    internal static Definition Get(Technique key) => byKey[(int)key];
}
