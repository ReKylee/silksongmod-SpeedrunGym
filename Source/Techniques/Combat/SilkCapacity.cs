using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SilkCapacity = new(
        "silk-capacity", "Silk capacity", Category.Combat, "Needle", "prompt_silkheart",
        Watch.None, order: 170,
        variations: [Line(At(Mark.Ready, Cue("full spool")), Cast, Slash.On(Mark.Attack))],
        description: "When the spool is full, hits give no silk. Cast a Silk Skill before your next hit to make room.",
        target: "Spend silk before the next hit at full capacity.",
        compose: static (play, move) => {
            var silk = play.Silk;
            var chain = move.Chain(800);
            silk.Spends.Add(chain);
            silk.Spent += now => {
                if (!move.Pinned) return;
                chain.Begin(now);
                move.Confirm(Mark.Cast);
            };
            silk.Wasted += () => move.Report(Verdict.Observed, "Full spool. Cast before the next hit.");
            silk.Attacked += now => {
                if (chain.Accept(Mark.Attack, now)) move.Confirm(Mark.Finish);
                chain.Reset();
            };
        });
}
