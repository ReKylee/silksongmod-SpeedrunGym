using System;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class NeedleReset {
    internal static readonly Pattern<(Game.Slash Slash, Game.Jump Jump)> GroundOpening =
        from slash in GroundSlash with { ExpiresOn = Jump }
        from jump in ShortJump
        select (slash, jump);

    // Leave room to diagnose a dash just after the attack cooldown has expired.
    private static readonly TimeSpan ResetWindow = TimeSpan.FromMilliseconds(650);

    internal static readonly Pattern<(Game.Slash First, Game.Dash Dash, Game.Slash Last)> Air = (
        from first in AirSlash with { Prompts = [.. Jump.Prompts, .. Slash.Prompts] }
        from finish in DashSlash.Air
        select (First: first, finish.Dash, Last: finish.Slash)
    ) with {
        Timeout = ResetWindow,
        Feedback = move => Reset(move.First, move.Dash, move.Last)
    };

    internal static readonly Pattern<(Game.Slash First, Game.Jump Jump, Game.Dash Dash, Game.Slash Last)> LowJump = (
        from start in GroundOpening
        from finish in DashSlash.Air with {
            Prompts = [.. DashSlash.Air.Prompts, new(null, "repeat")]
        }
        select (First: start.Slash, start.Jump, finish.Dash, Last: finish.Slash)
    ) with {
        Timeout = ResetWindow,
        Feedback = move => Reset(move.First, move.Dash, move.Last)
    };

    internal static bool ConsecutiveSwings(Game.Slash first, Game.Slash last) =>
        last.AttackNumber == first.AttackNumber + 1;

    private static Feedback[] Reset(Game.Slash first, Game.Dash dash, Game.Slash last) {
        if (!ConsecutiveSwings(first, last))
            return [new Blocked("Use two consecutive swings.")];

        var toDash = new Duration("First swing to air dash", first, dash);
        var remaining = dash.CooldownBefore ?? first.Cooldown - toDash.Value;
        var toSwing = last.ElapsedSince(dash);
        if (last.CooldownSkipped > TimeSpan.Zero || toSwing < remaining) return [toDash];

        // A parry can clear recovery early. An empty timer alone doesn't prove a late dash.
        bool recoveredBeforeDash = first.Cooldown > TimeSpan.Zero && toDash.Value >= first.Cooldown;
        if (!recoveredBeforeDash && remaining.GetValueOrDefault() <= TimeSpan.Zero)
            return [toDash, new Blocked("There was no attack cooldown to cancel.")];

        // Blame the dash only if the cooldown had already expired at the first
        // opportunity to swing. Unknown readiness leaves the cause ungraded.
        if (!recoveredBeforeDash && (last.DelayAfter(dash) is not { } delay || toSwing - delay < remaining))
            return [toDash, new Blocked("The second swing came after the first swing's cooldown ended.")];

        return [toDash, new Correction("The first swing's cooldown ended before the follow-up.",
            "Dash sooner after the first attack.")];
    }

    internal static readonly Technique Definition = new(
        "needle-reset", "Needle dash reset", Category.Combat, "Needle", "prompt_nail_art",
        [new(Air, "Air"), new(LowJump, "Low jump")],
        "Air dash to cancel the first swing. A short jump lets you land sooner and dash again.",
        "Swing on the first frame the dash allows.") {
        Name = "Nail dash resets",
        Aliases = "Slash dash slash Nail dash canceling",
        DefaultMarginMs = Pattern.DefaultMarginMs,
        WaitingHint = remaining => remaining switch {
            3 => "Tap Jump for a short hop.",
            2 => "Air dash now to cancel the swing.",
            _ => "Swing as soon as the air dash allows."
        },
        Resources = [
            CombatGuide("nail-dash-resets"),
            CombatClip("Air reset", "nail-dash-reset.gif"),
            CombatClip("Low jump reset", "nail-jump-dash.gif"),
            CombatClip("Low jump reset", "nail-jump-dash-slow.gif", "Slow motion"),
            Video(21, 34),
        ]
    };
}
