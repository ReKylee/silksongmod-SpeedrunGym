using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique NeedleReset = new(
        "needle-reset", "Needle dash reset", Category.Combat, "Needle", "prompt_nail_art",
        Watch.Dash | Watch.Attack, order: 10,
        variations: [Variant("air", "Air", Jump, Slash,
                At(Mark.AirDash, Press(Control.Dash)), EndSlash),
            Variant("low-jump", "Low jump", Slash, At(Mark.Jump, ShortJump),
                At(Mark.AirDash, Press(Control.Dash)), EndSlash, At(Mark.Ready, Cue("repeat")))],
        description: "Air dash to cancel the first swing. A short jump lets you land sooner and dash again.",
        target: "Swing on the first frame the dash allows.",
        timing: new(60, [Metric.SecondSlash]), name: "Nail dash resets",
        aliases: "Slash dash slash Nail dash canceling",
        resources: [
            CombatGuide("nail-dash-resets"),
            CombatClip("Air reset", "nail-dash-reset.gif"),
            CombatClip("Low jump reset", "nail-jump-dash.gif"),
            CombatClip("Low jump reset", "nail-jump-dash-slow.gif", "Slow motion"),
            Video(21, 34),
        ],
        compose: static (play, move) => {
            var swings = play.Nail;
            bool lowJump = false;
            int variant = 0;
            swings.AfterSwing(move, airborne => {
                lowJump = false;
                variant = airborne ? 0 : 1;
                move.Confirm(Mark.Attack, variant);
                move.Hint = "Swing registered. Waiting for an air dash.";
            });
            swings.Jumped += afterGroundSwing => {
                lowJump = afterGroundSwing;
                move.Confirm(Mark.Jump, lowJump ? 1 : 0);
            };
            swings.Dashed += startedInAir => {
                if (startedInAir || lowJump) move.Confirm(Mark.AirDash, variant);
                else move.Cancel();
                move.Hint = "Air dash registered. Waiting for the next swing.";
            };
            swings.Followed += (recovery, dash, now, delay) => {
                if (recovery.Confirmed(now))
                    move.Complete("Reset confirmed", new(Measure.Time(Metric.SecondSlash, delay)), "Reset", variant);
                else if (recovery.TooLate(dash))
                    move.Report(Verdict.Almost, "Dash sooner after the first attack.", compact: "Dash sooner");
                else move.Report(Verdict.Observed, "Air dash between swings");
            };
            swings.DashMissed += spent => move.Report(Verdict.Missed,
                spent ? "Land to refresh the air dash." : "Press Dash after the needle swing starts.",
                compact: spent ? "Land first" : "Swing first");
            swings.SwingMissed += pressed => move.Report(pressed ? Verdict.Missed : Verdict.Almost,
                pressed ? "Repress Attack after the dash." : "Attack again after the dash.", compact: "Attack again");
            swings.Cleared += move.Cancel;
        });
}
