using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.CircletSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothPogo {
    internal static void Define(CircletSequences circlet) {
        var strikes = circlet.Session.Circlet;
        var pogo = circlet.Session.Combat("sawtooth-pogo", "Circlet pogo cancel")
            .Group(GroupName, Icon)
            .Describe("Combine a circlet strike and a pogo on the same target.")
            .Target("Damage one target with both hits.")
            .Sequence();

        var strike = pogo.From(circlet.OpenCloak)
            .Then(strikes.StrikePogo, Press(circlet.Session.Inputs.Down), With(circlet.Session.Inputs.Attack))
            .If(hit => !hit.DoubleJump);
        pogo.On(strikes.StrikeEnded, hit => {
            if (hit.DoubleJump) return;
            if (!pogo.Has(strike)) {
                pogo.Cancel();
                return;
            }
            pogo.Measure(Measurement.Time(Composition.Duration, hit.PogoDelay));
            if (!hit.PogoDamage && hit.Damage == 0) {
                circlet.Miss(pogo, hit, SkillMatch.Combination);
                return;
            }
            bool paired = hit.SameTarget(Strike.Circlet | Strike.Pogo);
            circlet.Score(pogo, hit, SkillMatch.Combination, paired ? Verdict.Good : Verdict.Almost,
                paired ? "Circlet and pogo hit the same target"
                : !hit.PogoDamage ? "Bring the down attack into range."
                : hit.Damage == 0 ? OutOfRange : "Aim both hits at the same target.");
        });
    }
}
