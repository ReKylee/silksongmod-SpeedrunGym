using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Rise = (SpeedrunGym.Game.Jump Launch, SpeedrunGym.Game.Apex Peak);

namespace SpeedrunGym.Techniques.Movement;

internal static class LazymanJump {
    internal static readonly Pattern<Rise> Sequence = Finish(StepJump.Buffered);
    internal static readonly Pattern<Rise> OnSprintRelease = Finish(StepJump.Simultaneous);

    private static Pattern<Rise> Finish(Pattern<Game.Jump> opening) => (
        from launch in opening
        from peak in SprintJump.Peak.Before(Control.Jump.Released)
        select (launch, peak)
    ) with {
        Timeout = StepJump.RiseWindow,
        Prompts = opening.Prompts.Select(prompt =>
            prompt.Key == Control.Jump ? prompt with { Verb = "buffer and hold" } : prompt),
        Feedback = Describe
    };

    private static Feedback[] Describe(Rise move) {
        float rise = move.Peak.RiseFrom(move.Launch);
        var gain = SprintJump.Gain(rise);
        if (rise <= SprintJump.FullHeightMaximum)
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
