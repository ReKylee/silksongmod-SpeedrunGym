using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class SprintJump {
    internal static readonly Pattern<Game.Jump> Launch = SprintLaunch.Where(jump => !jump.UsedLedgeGrace);
    // A Stepjump's second ordinary jump still belongs to the same ascent.
    internal static readonly Pattern<Game.GameEvent> EndJump = Landing | DoubleJump | WallJump | Clawline | PogoContact;
    internal static readonly Pattern<Game.GameEvent> EndRise = EndJump | Dive;
    internal static readonly Pattern<Game.Apex> Peak = Apex with {
        ExpiresOn = EndRise,
        FinishWithin = JumpRise.Window
    };

    internal static readonly Pattern<JumpRise> Sequence = (
        from launch in Launch with { Prompts = [.. Sprint.Prompts, Control.Jump.Hold] }
        from peak in Peak with { ExpiresOn = EndRise | Dash, Prompts = [new(null, "reach full height")] }
        select new JumpRise(launch, peak)
    ) with {
        Feedback = Compare
    };

    internal static Height Gain(JumpRise jump) => new("Height gain", jump.Gain);

    private static Feedback[] Compare(JumpRise jump) {
        var height = new Height("Jump height", jump.Height);
        var gain = Gain(jump);
        if (jump.AboveFullHeight) return [height, gain, new Observation("Above full height")];
        if (jump.BelowFullHeight)
            return [height, gain, new Correction("Below full height.", jump.Peak.LastJumpRelease > jump.Launch.InputTick
                ? "Hold Jump longer."
                : "Try a level takeoff with clear space overhead.")];
        return [height, gain];
    }

    internal static readonly Technique Definition = new(
        "sprint-height", "Sprint jump height", TechniqueGroup.JumpInputs,
        [new(Sequence)],
        "Hold Jump until Hornet stops gaining height.",
        "Match the height of a full sprint jump.") {
        Icon = "prompt_swiftstep"
    };
}
