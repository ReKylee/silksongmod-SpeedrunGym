using System;
using System.Collections.Generic;
using SpeedrunGym.Sequences;
using GameTime = SpeedrunGym.Game.GameTime;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Movement;

internal static class QueuedWallJump {
    internal static readonly Pattern<Game.WallJump> Sequence = WallJumpAttempt
        .OfType<Game.WallJump>(jump => jump.Queued, otherwise: Explain) with {
            Feedback = Describe
        };

    private static IReadOnlyList<Feedback> Describe(Game.WallJump jump) {
        var report = new List<Feedback>(4);
        if (jump.InputDelay is { } delay)
            report.Add(new Duration("Walljump delay", delay, "Queue Jump sooner.") {
                Frames = jump.InputDelayFrames
            });

        if (WallCling.Repress(jump) is { } repress) report.Add(repress);
        // Only the delay before the press belongs to the player. The game chooses when to launch.
        if (jump.QueuedAt is { } queued && jump.Frame > queued.Frame)
            report.Add(new Duration("Time in walljump queue", GameTime.FromSeconds(jump.Time - queued.Time)) {
                Frames = jump.Frame - queued.Frame
            });
        else if (WallCling.Held(jump) is { } held) report.Add(held);
        return report;
    }

    private static Feedback? Explain(Game.GameEvent attempt) => attempt switch {
        Game.WallJump { ContactJump: true } jump => new Correction(
            jump.InputDelay is { } delay ? $"Jumped on contact, {delay.TotalMilliseconds:0} ms after reaching the wall."
                : "Jumped on contact.", "Queue Jump before touching the wall."),
        Game.WallJumpBlocked { NonSlider: true } => new Blocked("This wall blocks sliding."),
        Game.WallJumpBlocked { TooShort: true } => new Blocked("This wall is too short."),
        Game.WallJumpBlocked { OutsideReach: { } offset } => offset < TimeSpan.Zero
            ? new Correction($"Jump pressed {-offset.TotalMilliseconds:0} ms early.", "Wait until the wall is in reach.")
            : new Correction($"Jump pressed {offset.TotalMilliseconds:0} ms late.", "Press Jump before leaving walljump range."),
        Game.WallJumpBlocked { Distance: { } distance } =>
            new Correction($"Wall {distance:0.00} units out of reach.", "Move closer before pressing Jump."),
        Game.WallJumpBlocked { DashingDown: true } => new Blocked("The downward dash blocked the walljump."),
        Game.WallJumpBlocked { HorizontalHeld: true } => new Blocked("Walljump blocked despite horizontal input."),
        Game.WallJumpBlocked => new Correction("No horizontal input.", "Hold toward the wall as you press Jump."),
        _ => null
    };

    internal static readonly Technique Definition = new(
        "walljump", "Queued walljump", TechniqueGroup.Jumps,
        [new(Sequence)],
        "Queue Jump while approaching the wall. Use Wall cling to time a jump from contact.",
        "Jump as soon as the wall comes within reach.") {
        Icon = "Wall_Jump_Prompt",
        MeasureWallJumps = WallJumps.Queued,
        DefaultMarginMs = Pattern.DefaultMarginMs,
        AvailabilityWarning = static () => (Game.Availability.HasCloak, Game.Availability.CloaklessQueue) switch {
            (false, false) => "Queued walljumps require Drifter's Cloak on this version.",
            (false, null) => "Without Drifter's Cloak, only confirmed walljumps can be measured.",
            _ => null
        }
    };
}
