using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class LazymanJump {
    internal static readonly Pattern<JumpRise> Sequence = (
        from buffer in StepJump.Buffer
        from launch in StepJump.Launch with {
            FinishWithin = StepJump.BufferWindow,
            ExpiresOn = Control.Jump.Released | Landing
        }
        from peak in SprintJump.Peak with { ExpiresOn = SprintJump.EndRise | Control.Jump.Released }
        select new JumpRise(launch, peak)
    ) with {
        Prompts = StepJump.Buffer.Prompts.Select(prompt =>
            prompt.Key == Control.Jump ? prompt with { Verb = "buffer and hold" } : prompt),
        Feedback = Describe
    };

    private static Feedback[] Describe(JumpRise move) {
        var gain = SprintJump.Gain(move);
        if (!move.AboveFullHeight)
            return [gain, new Correction("No extra height.", "Buffer Jump closer to the end of the dash.")];
        return [gain];
    }

    internal static readonly Technique Definition = new(
        "lazyman-jump", "Lazyman jump", TechniqueGroup.Jumps,
        [new(Sequence)],
        "Release Sprint and buffer Jump near the end of the dash. Keep Jump held as Hornet dips. A Lazyman jump adds about 0.3 units of height.",
        "Keep Jump held until the peak.") {
        Icon = "prompt_swiftstep",
        ReportsStepGain = true,
        Name = "Lazyman Jumps",
        Resources = [
            MovementGuide("stepjumps--lazyman-jumps"),
            MovementClip("Hold through the peck", "lazyman-slow.gif", "Slow motion"),
            MovementClip("Height comparison", "stepjump-comparison.mp4"),
        ]
    };
}
