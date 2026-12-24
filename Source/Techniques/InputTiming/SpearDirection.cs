using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SpearDirection = new(
        "spear-direction", "Silkspear direction", Category.InputTiming, "Skill inputs", "Silk Spear",
        Watch.None, order: 40,
        variations: [Line(At(Mark.Ready, Cue("pogo or dash attack")), Together(Mark.Direction, Release(Control.Up), Release(Control.Down)), Cast)],
        description: "Holding Up or Down can select a tool and delay Silkspear, even with an empty tool slot.",
        target: "Cast Silkspear without holding Up or Down.",
        compose: static (play, move) => {
            var spear = play.Spears;
            spear.WatchCast(move, SpearWatch.Direction);
            spear.Opened += () => move.Confirm(Mark.Ready);
            spear.OpeningCancelled += move.Cancel;
            spear.Started += () => {
                if (spear.Input is not { Clear: true }) return;
                move.Confirm(Mark.Direction);
                move.Confirm(Mark.Cast);
            };
            spear.Resolved += () => {
                if (spear.Fired && spear.Input is { Clear: true }) move.Report(Verdict.Good, "Up and Down released");
            };
            spear.DirectionFailed += () => {
                move.Cancel();
                move.Report(Verdict.Observed, "Release Up and Down before spearing.");
            };
        });
}
