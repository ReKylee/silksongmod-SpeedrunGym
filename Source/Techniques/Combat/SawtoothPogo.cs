using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SawtoothPogo = new(
        "sawtooth-pogo", "Circlet pogo cancel", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        Watch.None, order: 140,
        variations: [Line(Jump, At(Mark.Effect, Hold(Control.Jump)), Pogo)],
        description: "Combine a circlet strike and a pogo on the same target.",
        target: "Damage one target with both hits.",
        compose: static (play, move) => {
            var circlet = play.Circlet;
            circlet.WatchCloak(move, CircletWatch.Pogo);
            circlet.DownAttack += () => move.Confirm(Mark.DownAttack);
            circlet.Finished += slash => {
                if (!move.Active || !slash.PogoStart.HasValue) {
                    move.Cancel();
                    return;
                }
                var hits = slash.Hits;
                if (!hits.PogoDamage && hits.CircletDamage == 0) {
                    slash.Miss(move, MatchKind.Combination);
                    return;
                }
                bool paired = hits.SameTarget(Strike.Circlet | Strike.Pogo);
                slash.Match(move, MatchKind.Combination, paired ? Verdict.Good : Verdict.Almost,
                    paired ? "Circlet and pogo hit the same target"
                    : !hits.PogoDamage ? "Bring the down attack into range."
                    : hits.CircletDamage == 0 ? "Open the cloak closer to the target." : "Aim both hits at the same target.");
            };
        });
}
