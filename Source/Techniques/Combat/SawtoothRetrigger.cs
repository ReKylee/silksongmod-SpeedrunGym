using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SawtoothRetrigger = new(
        "sawtooth-retrigger", "Circlet retrigger", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        Watch.Jump, order: 160,
        variations: [Line(At(Mark.Effect, Cue("cloak strike")),
            At(Mark.ReleaseJump, Release(Control.Jump)), At(Mark.Ready, Cue("slash ends")), At(Mark.Finish, Hold(Control.Jump)))],
        description: "Open the cloak again once the previous slash has ended.",
        target: "Hit with the second cloak slash.",
        compose: static (play, move) => {
            var circlet = play.Circlet;
            const int windowMs = 1200;
            circlet.WatchStrike(move, CircletWatch.Reopen, windowMs);
            circlet.Began += slash => {
                if (slash.DoubleJump) move.Cancel();
                else if (slash.Reopen is not { } gap || gap.Milliseconds > windowMs) move.Confirm(Mark.Effect);
            };
            circlet.FloatReleased += () => move.Confirm(Mark.ReleaseJump);
            circlet.Reopened += () => move.Confirm(Mark.Ready);
            circlet.ReopenCancelled += move.Cancel;
            circlet.RejectedStrike += _ => move.Cancel();
            circlet.Blocked += gap => move.Report(Verdict.Almost, "Wait for the previous slash to end.",
                new(Measure.Time(Metric.Gap, gap)));
            circlet.Finished += slash => {
                if (slash.Reopen is { } gap && gap.Milliseconds <= windowMs)
                    slash.Damage(move, MatchKind.Timing, "Retrigger connected");
            };
        });
}
