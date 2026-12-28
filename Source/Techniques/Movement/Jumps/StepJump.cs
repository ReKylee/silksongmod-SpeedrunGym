using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.InputTiming;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class StepJump {
    internal readonly record struct Opening(Game.Dash Dash, Game.ButtonChange SprintRelease,
        Game.ButtonChange Buffer, Game.JumpDip Dip);

    internal readonly record struct Match(Opening Start, Game.ButtonChange Release,
        Game.ButtonChange Repress, Game.Jump Launch, Game.Apex Peak);

    private static readonly TimeSpan BufferWindow = TimeSpan.FromMilliseconds(400);
    internal static readonly TimeSpan RiseWindow = TimeSpan.FromMilliseconds(1500);

    private static readonly Pattern<Game.ButtonChange> ReleaseSprint =
        Control.Sprint.Released.Where(edge => edge.GroundDashing);
    private static readonly Pattern<Game.ButtonChange> BufferJump =
        Control.Jump.Pressed.Where(edge => edge.GroundDashing) with { Prompts = [Control.Jump.Buffer] };

    internal static readonly Pattern<Opening> BufferedDip = EnterDip(
        from release in ReleaseSprint
        from buffer in BufferJump.Before(Control.Sprint.Pressed)
        select (release, buffer));

    internal static readonly Pattern<Opening> ReleaseDip = EnterDip(ReleaseSprint + BufferJump);

    private static Pattern<Opening> EnterDip(Pattern<(Game.ButtonChange Release, Game.ButtonChange Buffer)> inputs) =>
        from dash in ForwardDash
        where !dash.Airborne
        from press in inputs
        from dip in JumpDip.Before(Control.Jump.Released, Control.Sprint.Pressed)
        where dip.Within(BufferWindow, after: press.Release)
        select new Opening(dash, press.Release, press.Buffer, dip);

    internal static readonly Pattern<Game.Jump> Takeoff =
        SprintJump.Launch.Before(JumpDipEnd.Where(end => !end.Launching), Landing, DoubleJump, WallJump)
            with { Prompts = [] };

    // The input update can occur on either side of the launch callback.
    private static readonly Pattern<(Game.ButtonChange Press, Game.Jump Launch)> Lift = (
        from press in Control.Jump.Pressed with { Prompts = [Control.Jump.Hold] }
        from launch in Takeoff
        select (press, launch)
    ) | (
        from launch in Takeoff
        from press in Control.Jump.Pressed.Before(Apex, Landing, Dash, DoubleJump, WallJump) with {
            Missing = new Correction("No Jump press after releasing during the dip.",
                "Press Jump again on the next input frame and hold it.")
        }
        select (press, launch)
    );

    internal static readonly Pattern<Match> Sequence = Finish(BufferedDip);
    internal static readonly Pattern<Match> OnSprintRelease = Finish(ReleaseDip);

    private static Pattern<Match> Finish(Pattern<Opening> opening) => (
        from start in opening
        from release in Control.Jump.Released.Before(JumpDipEnd) with {
            Prompts = [Control.Jump.Release.WithContext("during peck")]
        }
        from lift in Lift
        where lift.Press.InputTick != release.InputTick && lift.Press.Within(RiseWindow, after: release)
        from peak in SprintJump.Peak
        select new Match(start, release, lift.Press, lift.Launch, peak)
    ) with {
        Timeout = RiseWindow,
        Margin = JumpRepress.DefaultMargin,
        Feedback = move => Describe(move, move.Peak.RiseFrom(move.Launch))
    };

    private static Feedback[] Describe(Match move, float rise) {
        var timing = JumpRepress.Timing(move.Release, move.Repress);
        var gain = SprintJump.Gain(rise);
        if (move.Peak.LastJumpRelease > move.Repress.InputTick)
            return [.. timing, gain, new Correction(
                "Jump released before the peak.", "Keep Jump held after the repress.")];
        if (rise <= SprintJump.FullHeightMaximum)
            return [.. timing, gain, new Correction(
                "No extra height.", "Try releasing Jump at a different point in the dip.")];
        return [.. timing, gain];
    }

    internal static readonly Technique Definition = new(
        "stepjump", "Stepjump", Category.Movement, "Jumps", "prompt_swiftstep",
        [new(Sequence, "Buffer after release"), new(OnSprintRelease, "Buffer on release")],
        "Release Jump as Hornet dips, then press and hold it again. A good Stepjump rises about 0.6 units higher than a normal jump.",
        "Press Jump again on the next input frame.") {
        Name = "Stepjumps",
        DefaultMarginMs = (float)JumpRepress.DefaultMargin.TotalMilliseconds,
        Resources = [
            MovementGuide("stepjumps--lazyman-jumps"),
            MovementClip("Jump repress", "stepjump-slow.gif", "Slow motion"),
            MovementClip("Height comparison", "stepjump-comparison.mp4"),
        ]
    };
}
