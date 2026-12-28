using System;
using SpeedrunGym.Sequences;
using GameTime = SpeedrunGym.Game.GameTime;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Movement;

internal static class WallCling {
    private const float MarginMs = 80;

    internal static readonly Pattern<Game.WallJump> Sequence = WallJumpAttempt
        .Where(attempt => attempt is Game.WallJump { SlideStarted: not null })
        .Select(attempt => (Game.WallJump)attempt) with {
            Prompts = WallJump.Prompts,
            Margin = TimeSpan.FromMilliseconds(MarginMs),
            Feedback = Describe
        };

    private static Feedback[] Describe(Game.WallJump jump) {
        var held = Held(jump, "Press Jump sooner after clinging.")!;
        return Repress(jump) is { } repress ? [held, repress] : [held];
    }

    /// <summary>
    /// Stop the cling timer when the game accepts Jump, even if it launches Hornet later.
    /// </summary>
    internal static Duration? Held(Game.WallJump jump, string? advice = null) =>
        jump.SlideStarted is { } slide
            ? new Duration("Wall cling", GameTime.FromSeconds((jump.QueuedAt?.Time ?? jump.Time) - slide.Time), advice) {
                Frames = (jump.QueuedAt?.Frame ?? jump.Frame) - slide.Frame
            }
            : null;

    internal static Duration? Repress(Game.WallJump jump) =>
        jump.Repress is { InputDelay: { } delay } press
            ? new Duration("Jump repress delay", delay) { Frames = press.InputDelayFrames }
            : null;

    internal static readonly Technique Definition = new(
        "wall-cling", "Wall cling", Category.InputTiming, "Jump inputs", "Wall_Jump_Prompt",
        [new(Sequence)],
        "Release Jump before you reach the wall so you can press it again on contact.",
        "Press Jump as soon as Hornet clings to the wall.") {
        DefaultMarginMs = MarginMs
    };
}
