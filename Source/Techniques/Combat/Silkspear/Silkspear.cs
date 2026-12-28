using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Combat;

internal static class Silkspear {
    internal readonly record struct Match(Game.SpearWindup Windup, Game.Cast Release);
    internal readonly record struct After<T>(T Opener, Match Spear);

    internal static readonly Pattern<Game.Cast> Release = Cast(Game.Skill.Silkspear) with {
        Prompts = [new(null, "spear released")]
    };
    internal static readonly Pattern<Game.Cast> Fire = Release.Before(SpearEnd) with {
        Missing = new Correction("Spear did not release.", "Let the spear release before cancelling.")
    };
    internal static readonly Pattern<Match> Sequence = From(SpearWindup);

    // The windup determines direction. The release confirms the cast.
    internal static Pattern<Match> From(Pattern<Game.SpearWindup> start) =>
        from windup in start
        from release in Fire
        select new Match(windup, release);

    internal static Pattern<After<Game.Slash>> AfterPogo(Pattern<Game.SpearWindup> windup) =>
        AfterAttack(Pogo, replacedBy: SprintAttack, windup);

    internal static Pattern<After<Game.SprintAttack>> AfterSprintAttack(Pattern<Game.SpearWindup> windup) =>
        AfterAttack(SprintAttack, replacedBy: Slash, windup);

    private static Pattern<After<T>> AfterAttack<T>(Pattern<T> attack, IPattern<Game.GameAction> replacedBy,
        Pattern<Game.SpearWindup> windup) where T : Game.GameAction {
        var cast = From(windup.Before(Dash, Clawline, Casts, replacedBy));
        return (
            from opener in attack
            from spear in cast
            select new After<T>(opener, spear)
        ) with { Feedback = Describe };
    }

    private static Feedback[] Describe<T>(After<T> move) where T : Game.GameAction {
        var windup = move.Spear.Windup;
        return [
            new ButtonState("Horizontal input at cast", windup.HorizontalHeld),
            Delay(move.Opener, windup, "Cast delay", "Cast sooner.", "Attack to spear windup")
        ];
    }

    /// <summary>
    /// The windup confirms the whole aim, including any direction released after the opener.
    /// The enclosing pattern supplies the position of that confirmation.
    /// </summary>
    internal static Pattern<Game.SpearWindup> Aim(bool rising, Control? release = null) {
        var horizontal = rising ? Control.Move.Hold : Control.Move.Release;
        return SpearWindup.Where(cast => cast.HorizontalHeld == rising) with {
            Prompts = release == null
                ? [horizontal, .. SpearWindup.Prompts]
                : [release.Release, horizontal with { Together = true }, .. SpearWindup.Prompts]
        };
    }

    internal static readonly Technique Definition = new(
        "spear-cancel", "Silkspear execution", Category.Combat, "Silkspear", "Silk Spear",
        [new(Sequence)],
        "Let the spear leave Hornet's hand before cancelling the cast.",
        "Finish the throw without interruption.") {
        Name = "Silkspear release",
        Aliases = "Spear Combat"
    };
}
