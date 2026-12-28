using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class NeedleReset {
    internal static readonly Pattern<(Game.Slash Slash, Game.Jump Jump)> GroundOpening =
        from slash in GroundSlash.Before(Jump)
        from jump in ShortJump
        select (slash, jump);

    private static readonly TimeSpan ResetWindow = TimeSpan.FromMilliseconds(1500);

    internal static readonly Pattern<(Game.Slash First, Game.Dash Dash, Game.Slash Last)> Air = (
        from first in AirSlash with { Prompts = [.. Jump.Prompts, .. Slash.Prompts] }
        from finish in AirDashSlash.Sequence
        select (First: first, finish.Dash, Last: finish.Slash)
    ) with {
        Timeout = ResetWindow,
        Feedback = move => Reset(move.First, move.Dash, move.Last)
    };

    internal static readonly Pattern<(Game.Slash First, Game.Jump Jump, Game.Dash Dash, Game.Slash Last)> LowJump = (
        from start in GroundOpening
        from finish in AirDashSlash.Sequence with {
            Prompts = [.. AirDashSlash.Sequence.Prompts, new(null, "repeat")]
        }
        select (First: start.Slash, start.Jump, finish.Dash, Last: finish.Slash)
    ) with {
        Timeout = ResetWindow,
        Feedback = move => Reset(move.First, move.Dash, move.Last)
    };

    private static Feedback[] Reset(Game.Slash first, Game.Dash dash, Game.Slash last) {
        if (last.AttackNumber != first.AttackNumber + 1)
            return [new Blocked("Use two consecutive swings.")];
        if (last.CooldownSkipped > TimeSpan.Zero) return [];

        // The next swing overwrites the timer. Prefer the latest sample of the first swing's cooldown.
        var elapsed = dash.ElapsedSince(first);
        var remaining = dash.CooldownBefore ?? first.Cooldown - elapsed;
        if (last.ElapsedSince(dash) < remaining) return [];
        if (dash.CooldownBefore == TimeSpan.Zero && first.Cooldown > TimeSpan.Zero && elapsed >= first.Cooldown)
            return [new Correction("The first swing's cooldown had expired when you dashed.",
                "Dash sooner after the first attack.")];
        return [new Blocked(remaining > TimeSpan.Zero
            ? "The second swing came after the first swing's cooldown ended."
            : "There was no attack cooldown to cancel.")];
    }

    internal static readonly Technique Definition = new(
        "needle-reset", "Needle dash reset", Category.Combat, "Needle", "prompt_nail_art",
        [new(Air, "Air"), new(LowJump, "Low jump")],
        "Air dash to cancel the first swing. A short jump lets you land sooner and dash again.",
        "Swing on the first frame the dash allows.") {
        Name = "Nail dash resets",
        Aliases = "Slash dash slash Nail dash canceling",
        DefaultMarginMs = 60f,
        WaitingHint = remaining => remaining == 1
            ? "Swing as soon as the air dash allows."
            : "Air dash now to cancel the swing.",
        Resources = [
            CombatGuide("nail-dash-resets"),
            CombatClip("Air reset", "nail-dash-reset.gif"),
            CombatClip("Low jump reset", "nail-jump-dash.gif"),
            CombatClip("Low jump reset", "nail-jump-dash-slow.gif", "Slow motion"),
            Video(21, 34),
        ]
    };
}
