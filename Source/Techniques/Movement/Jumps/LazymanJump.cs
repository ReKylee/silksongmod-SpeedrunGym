using System.Linq;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Rise = (SpeedrunGym.Techniques.Movement.StepJump.Opening Start, SpeedrunGym.Game.Jump Launch, SpeedrunGym.Game.Apex Peak);

namespace SpeedrunGym.Techniques.Movement;

internal static class LazymanJump {
    internal static readonly Pattern<Rise> Sequence = Finish(StepJump.BufferedDip);
    internal static readonly Pattern<Rise> OnSprintRelease = Finish(StepJump.ReleaseDip);

    /// <summary>
    /// The height guide also needs held jumps that fall short of the extra height.
    /// </summary>
    internal static Pattern<Rise> Held(Pattern<StepJump.Opening> opening) => (
        from start in opening
        from launch in StepJump.Takeoff.Before(Control.Jump.Released)
        from peak in SprintJump.Peak.Before(Control.Jump.Released)
        select (start, launch, peak)
    ) with {
        Timeout = StepJump.RiseWindow
    };

    private static Pattern<Rise> Finish(Pattern<StepJump.Opening> opening) =>
        Held(opening).Where(move => move.Peak.RiseFrom(move.Launch) > SprintJump.FullHeightMaximum) with {
            Prompts = opening.Prompts.Select(prompt =>
                prompt.Key == Control.Jump ? prompt with { Verb = "buffer and hold" } : prompt),
            Feedback = move => [SprintJump.Gain(move.Peak.RiseFrom(move.Launch))]
        };

    internal static readonly Technique Definition = new(
        "lazyman-jump", "Lazyman jump", Category.Movement, "Jumps", "prompt_swiftstep",
        [new(Sequence, "Buffer after release"), new(OnSprintRelease, "Buffer on release")],
        "Keep Jump held as Hornet dips. A Lazyman jump rises about 0.3 units higher than a normal jump.",
        "Keep Jump held until takeoff.") {
        Name = "Lazyman Jumps",
        Resources = [
            MovementGuide("stepjumps--lazyman-jumps"),
            MovementClip("Hold through the peck", "lazyman-slow.gif", "Slow motion"),
            MovementClip("Height comparison", "stepjump-comparison.mp4"),
        ]
    };
}
