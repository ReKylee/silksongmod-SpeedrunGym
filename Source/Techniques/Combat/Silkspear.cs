using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique Silkspear = new(
        "spear-cancel", "Silkspear execution", Category.Combat, "Silkspear", "Silk Spear",
        Watch.None, order: 60,
        variations: [Line(Cast, At(Mark.Finish, Cue("spear released")))],
        description: "Let the spear leave Hornet's hand before cancelling the cast.",
        target: "Finish the throw without interruption.",
        name: "Silkspear release", aliases: "Spear Combat",
        compose: static (play, move) => {
            var spear = play.Spears;
            spear.WatchCast(move);
            spear.Started += () => move.Confirm(Mark.Cast);
            spear.Resolved += () => spear.Match(move, MatchKind.Basic, "Spear released");
        });
}
