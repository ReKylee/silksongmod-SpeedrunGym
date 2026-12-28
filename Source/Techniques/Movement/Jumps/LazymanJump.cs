using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class LazymanJump {
    internal static readonly Pattern<JumpRise> Sequence = Finish(StepJump.Buffered);
    internal static readonly Pattern<JumpRise> OnSprintRelease = Finish(StepJump.Simultaneous);

    private static Pattern<JumpRise> Finish(Pattern<Game.Jump> opening) => (
        from launch in opening
        from peak in Apex with { ExpiresOn = Landing | Control.Jump.Released }
        select new JumpRise(launch, peak)
    ) with {
        Timeout = JumpRise.Window,
        Prompts = opening.Prompts.Select(prompt =>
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
        "lazyman-jump", "Lazyman jump", Category.Movement, "Jumps", "prompt_swiftstep",
        [new(Sequence, "Buffer after release"), new(OnSprintRelease, "Buffer on release")],
        "Keep Jump held as Hornet dips. A Lazyman jump rises about 0.3 units higher than a normal jump.",
        "Keep Jump held until the peak.") {
        Name = "Lazyman Jumps",
        Resources = [
            MovementGuide("stepjumps--lazyman-jumps"),
            MovementClip("Hold through the peck", "lazyman-slow.gif", "Slow motion"),
            MovementClip("Height comparison", "stepjump-comparison.mp4"),
        ]
    };
}
