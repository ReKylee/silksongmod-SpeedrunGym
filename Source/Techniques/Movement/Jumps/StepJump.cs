using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.InputTiming;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class StepJump {
    private static readonly TimeSpan QueuedPress = TimeSpan.FromMilliseconds(100);
    internal static readonly TimeSpan BufferWindow = TimeSpan.FromMilliseconds(400);

    // InControl commits both buttons before notifying listeners. Read Sprint at
    // the Jump press so a release on the same tick works in either callback order.
    internal static readonly Pattern<Game.ButtonChange> Buffer =
        from dash in ForwardDash
        where !dash.Airborne
        from press in Control.Jump.Pressed with {
            ExpiresOn = Landing,
            Prompts = [Control.Sprint.Release, Control.Jump.Buffer]
        }
        where press.GroundDashing && !press.SprintHeld
        select press;

    // The skid can launch without a sprint jump animation.
    internal static readonly Pattern<Game.Jump> Launch = Jump.Where(jump => !jump.UsedLedgeGrace) with {
        Prompts = []
    };

    internal static readonly Pattern<JumpRise> Sequence = Build();

    private static Pattern<JumpRise> Build() {
        var release = Control.Jump.Released with {
            Prompts = [Control.Jump.Release.WithContext("during peck")]
        };
        // A short hop into a slash can share the buffer. Its release belongs
        // to the attack and shouldn't prompt the player to repress Jump.
        var afterLaunch =
            from launch in Launch
            from edge in release with { ExpiresOn = Apex | SprintJump.EndJump | Slash }
            select (launch, edge);

        // RegainControl can consume the queued press after Jump was released.
        // A new press before takeoff can no longer confirm the original buffer.
        var beforeLaunch =
            from edge in release
            from launch in Launch with { ExpiresOn = SprintJump.EndRise | Control.Jump.Pressed }
            select (launch, edge);

        var step = (
            from buffer in Buffer
            from dip in (afterLaunch | beforeLaunch) with { FinishWithin = BufferWindow }
            where dip.edge.InputTick > dip.launch.InputTick || dip.launch.Within(QueuedPress, after: buffer)
            from press in Control.Jump.Pressed with {
                ExpiresOn = Apex | SprintJump.EndRise,
                FinishWithin = Game.ButtonChange.JumpRepressWindow,
                Prompts = [Control.Jump.Hold],
                Missing = new Correction("No Jump press after releasing during the dip.",
                    "Press Jump again on the next input frame and hold it.")
            }
            from peak in SprintJump.Peak
            select (jump: new JumpRise(dip.launch, peak), release: dip.edge, press)
        ) with {
            Margin = JumpRepress.DefaultMargin,
            Feedback = move => Describe(move.jump, move.release, move.press)
        };
        return step.Select(move => move.jump);
    }

    private static Feedback[] Describe(JumpRise jump, Game.ButtonChange release, Game.ButtonChange press) {
        var timing = JumpRepress.Timing(release, press);
        var gain = SprintJump.Gain(jump);
        if (jump.Peak.LastJumpRelease > press.InputTick)
            return [.. timing, gain, new Correction(
                "Jump released before the peak.", "Keep Jump held after the repress.")];
        if (!jump.AboveFullHeight)
            return [.. timing, gain, new Correction(
                "No extra height.", "Try releasing Jump at a different point in the dip.")];
        if (jump.Height <= JumpRise.FullHeightMaximum + jump.Launch.RisePerTick)
            return [.. timing, gain, new Correction(
                "Lazyman height.", "Adjust the release during the dip to gain another step.")];
        return [.. timing, gain];
    }

    internal static readonly Technique Definition = new(
        "stepjump", "Stepjump", TechniqueGroup.Jumps,
        [new(Sequence)],
        "Release Sprint and buffer Jump near the end of the dash. As Hornet dips, release Jump, then press and hold it again. A good Stepjump adds about 0.6 units of height.",
        "Press Jump again on the next input frame.") {
        Icon = "prompt_swiftstep",
        ReportsStepGain = true,
        Name = "Stepjumps",
        DefaultMarginMs = (float)JumpRepress.DefaultMargin.TotalMilliseconds,
        Resources = [
            MovementGuide("stepjumps--lazyman-jumps"),
            MovementClip("Jump repress", "stepjump-slow.gif", "Slow motion"),
            MovementClip("Height comparison", "stepjump-comparison.mp4"),
        ]
    };
}
