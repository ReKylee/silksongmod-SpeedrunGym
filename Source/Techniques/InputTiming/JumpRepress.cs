using System;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.InputTiming;

internal static class JumpRepress {
    internal static readonly TimeSpan DefaultMargin = TimeSpan.FromMilliseconds(80);

    internal static readonly Pattern<(Game.ButtonChange Release, Game.ButtonChange Press)> Sequence = (
        from release in Control.Jump.Released
        where release.CanMeasureJumpRepress
        from press in Control.Jump.Pressed with { ExpiresOn = Landing }
        where press.CanMeasureJumpRepress
        select (release, press)
    ) with {
        Timeout = Game.ButtonChange.JumpRepressWindow,
        Margin = DefaultMargin,
        Feedback = move => Timing(move.release, move.press)
    };

    internal static Feedback[] Timing(Game.ButtonChange release, Game.ButtonChange press) {
        var gap = new Duration("Jump release to repress", release, press);
        bool immediate = press.InputTick == release.InputTick + 1;
        var delay = immediate ? TimeSpan.Zero : press.DelayAfter(release);
        return delay is { } measured
            ? [gap, new Duration("Jump repress delay", measured, "Repress Jump sooner.") {
                Frames = immediate ? 0 : press.DelayFramesAfter(release)
            }]
            : [gap];
    }

    internal static readonly Technique Definition = new(
        "jump-repress", "Jump repress", TechniqueGroup.JumpInputs,
        [new(Sequence)],
        "Time your next Jump press for the cloak, wings or a walljump.",
        "Press again on the next input frame.") {
        MeasureWallJumps = WallJumps.All,
        DefaultMarginMs = (float)DefaultMargin.TotalMilliseconds
    };
}
