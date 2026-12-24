using SpeedrunGym.Practice.Sequences;
using SpeedrunGym.Techniques.Combat;
using SpeedrunGym.Techniques.InputTiming;
using SpeedrunGym.Techniques.Movement;

namespace SpeedrunGym.Practice;

internal static class TechniqueCatalog {
    internal static void Register(PracticeSession session) {
        var (cancel, combo) = session.SprintCancel();
        var pogo = session.PogoContact();
        var clawline = session.Clawline();
        NeutralPogo.Define(session);
        JumpDash.Define(session);
        PogoDash.Define(session);
        TransitionDash.Define(session);
        CoyoteJump.Define(session);
        var dip = session.DashIntoDip();
        LazymanJump.Define(session, dip);
        StepJump.Define(session, dip);
        WallJump.Define(session);
        Vault.Define(session);
        DashBind.Define(session);
        DownDashGlide.Define(session, pogo);
        ClawlineDash.Define(session, clawline);
        PogoDashThrough.Define(session, pogo, clawline);
        DashAttackDash.Define(session, cancel);
        BrewMovement.Define(session);

        NeedleReset.Define(session);
        Sequence? triple = null;
        var pair = DashSlashReset.Define(session, combo, () => triple is { Tracked: true, Running: true });
        triple = TripleHit.Define(session, combo, pair);
        PogoDashSlash.Define(session, pogo);
        ClawlineCombo.Define(session, clawline);
        var spear = new SpearSequences(session);
        Silkspear.Define(spear);
        LandingSpear.Define(spear);
        TurnaroundSpear.Define(spear);
        WallSpear.Define(spear);
        DashAttackSpear.Define(spear);
        PogoSpear.Define(spear);
        var circlet = new CircletSequences(session);
        SawtoothFloat.Define(circlet);
        SawtoothDoubleJump.Define(circlet);
        SawtoothPogo.Define(circlet);
        SawtoothTurnaround.Define(circlet);
        SawtoothRetrigger.Define(circlet);
        SilkCapacity.Define(session);

        SprintJump.Define(session);
        WallCling.Define(session);
        JumpRepress.Define(session);
        SpearDirection.Define(spear);
    }
}
