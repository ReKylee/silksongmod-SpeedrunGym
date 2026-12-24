using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Game;

internal sealed class WallReader(PracticeSession session, PlayerInputs inputs, WallTiming timing) {
    private bool ReachKnown(HeroController hero) => session.Watches(Technique.WallJump)
        && (hero.playerData.hasBrolly || session.Capabilities.CloaklessWalljumpQueue == Support.Supported);

    private bool TowardWall(HeroController hero) => hero.cState.facingRight ? inputs.Horizontal > 0 : inputs.Horizontal < 0;

    internal void BeforeHero(HeroController hero, Tick now) {
        var s = hero.cState;
        if (!s.onGround) {
            bool toward = TowardWall(hero);
            timing.ObserveContact(now, s.touchingWall || s.wallSliding, WallProbe.Clinging(hero), toward);
            if (ReachKnown(hero)) timing.ObserveReach(now, WallProbe.Check(hero, inputs.Horizontal), toward);
        }
        timing.BeforeJump(now, inputs[Control.Jump].Edge, s.onGround, s.dashing,
            hero.queuedWallJumpInterrupt, GameBindings.Queued(hero, Control.Jump));
    }

    internal void AfterHero(HeroController hero, Tick now) {
        var s = hero.cState;
        if (timing.Launched(now) || s.onGround) return;
        timing.ObserveContact(now, s.touchingWall || s.wallSliding, WallProbe.Clinging(hero), TowardWall(hero));
        timing.ReleaseBuffer(hero.queuedWallJumpInterrupt, GameBindings.Queued(hero, Control.Jump));
        if (hero.queuedWallJumpInterrupt || !ReachKnown(hero)) return;
        if (inputs.Pressed(Control.Jump) && hero.playerData.hasWalljump) {
            float held = GameBindings.Horizontal(hero);
            var block = WallProbe.Check(hero, held);
            float? gap = block == WallBlock.OutOfReach ? WallProbe.Gap(hero) : null;
            timing.Miss(now, block, gap, Mathf.Abs(hero.move_input) <= Mathf.Epsilon && Mathf.Abs(held) > Mathf.Epsilon);
        }
        timing.SettleMiss(now);
    }
}
