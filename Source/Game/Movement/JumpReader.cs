using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;

namespace SpeedrunGym.Game;

internal sealed class JumpReader(PracticeSession session, JumpHeightReader height, ThrustReader thrusts,
    PlayerInputReader inputs) {
    private bool? bufferedJump;
    internal bool ExecutingQueue { get; set; }

    internal void Reset() {
        bufferedJump = null;
        ExecutingQueue = false;
    }

    internal void ClearInput() {
        session.Sprints.InputCleared();
        session.Presses.Reset();
        height.ClearInput();
    }

    internal void Jump(HeroController hero, Tick now, bool fromLedge, bool checkSprint) {
        if (!checkSprint) {
            bufferedJump = fromLedge;
            return;
        }
        Launch(hero, now, fromLedge);
    }

    internal void RegainedControl(HeroController hero, Tick now) {
        if (bufferedJump is not { } fromLedge) return;
        bufferedJump = null;
        Launch(hero, now, fromLedge);
    }

    private void Launch(HeroController hero, Tick now, bool fromLedge) {
        bool sprint = hero.cState.shuttleCock;
        if (height.Enabled) height.Jump(hero, now, sprint, fromLedge, session.Inputs.Jump.Held, session.LandingTiming?.LandingMs);
        inputs.OnJump(hero, now, sprint);
    }

    internal void Landing(HeroController hero, Tick now) {
        if (height.Enabled) height.Land(hero);
        thrusts.Land(hero, now);
        session.Landed.Emit(now);
    }

    internal void WallJump(HeroController hero, Tick now) {
        session.Inputs.WallJumped.Emit(now);
        if (height.Enabled) height.Interrupt(hero);
        bool timed = session.Walls.LaunchWall(now, ExecutingQueue, session.Presses);
        if (height.Enabled) height.WallJump(hero, now, timed);
    }
}
