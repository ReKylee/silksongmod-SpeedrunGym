using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.InputTiming;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class StepJump {
    internal readonly record struct Match(Game.Jump Launch, Game.ButtonChange Release,
        Game.ButtonChange Repress, Game.Apex Peak);

    private static readonly TimeSpan BufferWindow = TimeSpan.FromMilliseconds(400);
    internal static readonly TimeSpan RiseWindow = TimeSpan.FromMilliseconds(1500);

    private static readonly Pattern<Game.ButtonChange> ReleaseSprint =
        Control.Sprint.Released.Where(edge => edge.GroundDashing);
    private static readonly Pattern<Game.ButtonChange> BufferJump =
        Control.Jump.Pressed.Where(edge => edge.GroundDashing) with { Prompts = [Control.Jump.Buffer] };

    internal static readonly Pattern<Game.Jump> Buffered = Takeoff(
        from release in ReleaseSprint
        from buffer in BufferJump.Before(Control.Sprint.Pressed)
        select (release, buffer));

    internal static readonly Pattern<Game.Jump> Simultaneous = Takeoff(ReleaseSprint + BufferJump);

    // After Sprint is released the game can launch from a skid without entering
    // the sprint jump animation. Measure from the first jump even if a repress starts another.
    private static Pattern<Game.Jump> Takeoff(Pattern<(Game.ButtonChange Release, Game.ButtonChange Buffer)> inputs) =>
        from dash in ForwardDash
        where !dash.Airborne
        from press in inputs
        from launch in Jump.Before(Control.Jump.Released, Control.Sprint.Pressed, Landing, DoubleJump, WallJump)
            with { Prompts = [] }
        where !launch.UsedLedgeGrace && launch.Within(BufferWindow, after: press.Release)
        select launch;

    internal static readonly Pattern<Match> Sequence = Finish(Buffered);
    internal static readonly Pattern<Match> OnSprintRelease = Finish(Simultaneous);

    private static Pattern<Match> Finish(Pattern<Game.Jump> opening) => (
        from launch in opening
        from release in Control.Jump.Released.Before(Apex, Landing, Dash, DoubleJump, WallJump) with {
            Prompts = [Control.Jump.Release.WithContext("during peck")]
        }
        from press in Control.Jump.Pressed.Before(Apex, Landing, Dash, DoubleJump, WallJump) with {
            Prompts = [Control.Jump.Hold],
            Missing = new Correction("No Jump press after releasing during the dip.",
                "Press Jump again on the next input frame and hold it.")
        }
        from peak in SprintJump.Peak
        select new Match(launch, release, press, peak)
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
        if (rise <= SprintJump.FullHeightMaximum + move.Launch.RisePerTick)
            return [.. timing, gain, new Correction(
                "Lazyman height.", "Adjust the release during the dip to gain another step.")];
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
