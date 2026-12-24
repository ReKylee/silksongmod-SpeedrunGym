using UnityEngine;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;

namespace SpeedrunGym.Game;

internal sealed class WallReader(PlayerInputs inputs, WallTiming timing) {
    private WallBlock? atPress;

    private bool TowardWall(HeroController hero) => hero.cState.facingRight ? inputs.Horizontal > 0 : inputs.Horizontal < 0;

    internal void BeforeHero(HeroController hero, Tick now) {
        var s = hero.cState;
        var jump = inputs[Control.Jump];
        if (!timing.NeedsContact) {
            timing.BeforeJump(now, jump.Edge, s.onGround, s.dashing, false, false);
            return;
        }
        atPress = null;
        if (!s.onGround) {
            bool toward = TowardWall(hero);
            timing.ObserveContact(now, s.touchingWall || s.wallSliding, WallProbe.Clinging(hero), toward);
            if (timing.ReadReach && (hero.playerData.hasBrolly || timing.AllowCloakless)) {
                var block = WallProbe.Check(hero, inputs.Horizontal);
                timing.ObserveReach(now, block, toward);
                if (jump.Pressed) atPress = block;
            }
        }
        timing.BeforeJump(now, jump.Edge, s.onGround, s.dashing,
            hero.queuedWallJumpInterrupt, GameBindings.Queued(hero, QueuedAction.Jump));
    }

    internal void AfterHero(HeroController hero, Tick now) {
        var s = hero.cState;
        if (timing.Launched(now) || s.onGround) return;
        timing.ObserveContact(now, s.touchingWall || s.wallSliding, WallProbe.Clinging(hero), TowardWall(hero));
        timing.ReleaseBuffer(hero.queuedWallJumpInterrupt, GameBindings.Queued(hero, QueuedAction.Jump));
        if (!timing.ReadReach || hero.queuedWallJumpInterrupt) return;
        if (atPress is { } block && block != WallBlock.Locked) {
            float? gap = block == WallBlock.OutOfReach && !timing.JustLeftReach(now) ? WallProbe.Gap(hero) : null;
            timing.Miss(now, block, gap, Mathf.Abs(hero.move_input) <= Mathf.Epsilon && Mathf.Abs(inputs.Horizontal) > Mathf.Epsilon);
        }
        timing.SettleMiss(now);
    }
}
