using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using UnityEngine;

namespace SpeedrunGym.Game;

internal sealed class WallReader(WallJumps walls, JumpPresses presses, PlayerInputReader inputs) {
    internal void BeforeHero(HeroController hero, Tick now, Ability abilities, ControlState jump) {
        var state = hero.cState;
        if (state.onGround) return;
        bool toward = TowardWall(hero);
        bool clinging = state.touchingWall && state.wallSliding && !hero.wallLocked && !hero.queuedWallJumpInterrupt;
        walls.Contact(now, state.touchingWall || state.wallSliding, clinging, toward);
        if (jump.Pressed && !state.dashing) walls.Press(now);

        if (!walls.WatchesReach || (abilities & Ability.WallReach) == 0 || hero.queuedWallJumpInterrupt) return;
        // A press uses the game's queue result. Only earlier opportunities need sampling.
        if (jump.Pressed) walls.QueuePress = now.Frame;
        else walls.Reach(now, !state.touchingNonSlider && hero.CanChainWallJumps() &&
            hero.IsFacingNearWall(hero.WALLJUMP_BROLLY_RAY_LENGTH, Color.green, out _), toward);
    }

    private bool TowardWall(HeroController hero) => hero.cState.facingRight ? inputs.Horizontal > 0 : inputs.Horizontal < 0;

    internal void WallQueued(HeroController hero, Tick now, bool accepted) {
        if (!walls.WatchesReach) return;
        bool pressed = walls.QueuePress == now.Frame;
        walls.QueuePress = null;
        if (accepted) {
            if (pressed) walls.Reach(now, true, TowardWall(hero));
            walls.QueueWallJump(now);
        }
        else if (pressed) {
            var reason = hero.cState.touchingNonSlider ? WallBlock.NonSlider
                : hero.dashingDown ? WallBlock.DownDash
                : !hero.CanChainWallJumps() ? WallBlock.NoDirection
                : WallBlock.OutOfReach;
            walls.RejectedWallInput(now, reason, Mathf.Abs(hero.move_input) <= Mathf.Epsilon && inputs.Horizontal != 0);
        }
    }

    internal void AfterHero(HeroController hero, Tick now) {
        bool queued = hero.queuedWallJumpInterrupt;
        bool buffered = inputs.JumpBuffered(hero);
        if (walls.InputPending) walls.FinishWallInput(now, queued, buffered);
        if (!queued && !buffered && presses.Pending) presses.Clear(now);
    }
}
