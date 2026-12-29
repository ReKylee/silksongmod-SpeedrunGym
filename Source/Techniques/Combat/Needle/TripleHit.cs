using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques.Movement;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class TripleHit {
    internal readonly record struct Match(Game.SprintAttack Attack, Game.Dash Cancel, Game.Slash Middle,
        Game.Jump Jump, Game.Dash Dash, Game.Slash Last);

    internal static readonly Pattern<Match> GroundStrike = Complete(NeedleReset.GroundOpening);

    internal static readonly Pattern<Match> AirStrike = Complete(
        from jump in ShortJump with { ExpiresOn = Slash }
        from slash in AirSlash with {
            ExpiresOn = Landing,
            Missing = new Correction("No swing during the jump.", "Slash sideways as you jump.")
        }
        select (slash, jump));

    private static Pattern<Match> Complete(Pattern<(Game.Slash Slash, Game.Jump Jump)> pair) {
        // Both middle actions share one deadline. The air dash and final slash each get their own.
        var opening = (
            from start in DashNailDash.Opening
            from middle in pair with { FinishWithin = DashNailDash.AfterCancel }
            select (start.Attack, start.Cancel, middle.Slash, middle.Jump)
        ) with {
            Feedback = move => {
                var timing = Delay(move.Cancel, move.Slash, "Middle slash delay",
                    "Slash sooner after the first dash.", "Cancel dash to middle swing");
                return move.Slash.Direction.IsHorizontal ? [timing]
                    : [timing, new Correction("The middle slash was vertical.", "Slash sideways as you jump.")];
            }
        };

        return (
            from start in opening
            from finish in DashSlash.Air with {
                Timeout = DashNailDash.AfterCancel,
                Missing = new Correction("No air dash after the jump and slash.", "Dash forward in the air.")
            }
            select new Match(start.Attack, start.Cancel, start.Slash, start.Jump, finish.Dash, finish.Slash)
        ) with {
            Feedback = Finish
        };
    }

    private static readonly Correction ExtraAttack =
        new("An extra attack interrupted the reset.", "Air dash straight after the middle slash.");
    private static readonly Correction VerticalFinish =
        new("The last slash was vertical.", "Slash sideways after the air dash.");

    private static Feedback[] Finish(Match hit) {
        bool consecutive = NeedleReset.ConsecutiveSwings(hit.Middle, hit.Last);
        if (hit.Last.Direction.IsHorizontal) return consecutive ? [] : [ExtraAttack];
        return consecutive ? [VerticalFinish] : [ExtraAttack, VerticalFinish];
    }

    internal static readonly Technique Definition = new(
        "triple-hit", "Triple hit", Category.Combat, "Needle", "prompt_nail_art",
        [new(GroundStrike, "Slash first"), new(AirStrike, "Jump first")],
        "Cancel a sprint attack with a forward dash. Tap Jump as you slash sideways, then air dash low and slash sideways again.",
        "Jump and the middle slash can come in either order or together. Swing as soon as each dash allows.") {
        Aliases = "Triple hits",
        DefaultMarginMs = Pattern.DefaultMarginMs,
        Resources = [Video(28, 37)]
    };
}
