using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Movement;

internal static class SprintJump {
    internal const float FullHeight = 5.483998f;
    internal const float Tolerance = 0.04f;
    internal const float FullHeightMaximum = FullHeight + Tolerance;

    internal static readonly Pattern<Game.Jump> Launch = SprintLaunch.Where(jump => !jump.UsedLedgeGrace);
    internal static readonly Pattern<Game.Apex> Peak = Apex.Before(Landing, Dash, DoubleJump, WallJump, Dive);

    internal static readonly Pattern<(Game.Jump Launch, Game.Apex Peak)> Sequence = (
        from launch in Launch with { Prompts = [.. Sprint.Prompts, Control.Jump.Hold] }
        from peak in Peak with { Prompts = [new(null, "reach full height")] }
        select (launch, peak)
    ) with {
        Feedback = jump => Compare(jump.peak.RiseFrom(jump.launch), jump.peak.LastJumpRelease > jump.launch.InputTick)
    };

    internal static Height Gain(float rise) => new("Height gain", rise - FullHeight);

    private static Feedback[] Compare(float rise, bool released) {
        var height = new Height("Jump height", rise);
        var gain = Gain(rise);
        if (rise > FullHeightMaximum) return [height, gain, new Observation("Above full height")];
        if (rise < FullHeight - Tolerance)
            return [height, gain, new Correction("Below full height.", released
                ? "Hold Jump longer."
                : "Try a level takeoff with clear space overhead.")];
        return [height, gain];
    }

    internal static readonly Technique Definition = new(
        "sprint-height", "Sprint jump height", Category.InputTiming, "Jump inputs", "prompt_swiftstep",
        [new(Sequence)],
        "Hold Jump until Hornet stops gaining height.",
        "Match the height of a full sprint jump.");
}
