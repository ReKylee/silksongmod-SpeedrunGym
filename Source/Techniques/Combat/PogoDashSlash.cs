using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique PogoDashSlash = new(
        "pogo-dash-slash", "Pogo dash slash", Category.Combat, "Needle", "prompt_nail_art",
        Watch.Attack, order: 40,
        variations: [Variant("turnaround", "Turnaround", [.. PogoThrough, Dash, Together(Mark.Finish, Turn, Press(Control.Attack))]),
            Variant("forward", "Forward", [.. PogoThrough, Dash, EndSlash])],
        description: "Turn back after passing through the target, or slash forward to chase it.",
        target: "Slash horizontally as soon as the dash allows.",
        timing: new(60, [Metric.Slash]),
        resources: [
            CombatGuide("pogo-dash-slash"),
            CombatClip("Turnaround slash", "pogo-dash-slash.gif"),
            Video(21, 52, "Practice spot"),
        ],
        compose: static (play, move) => {
            play.Contacts.Pogo.AfterDash(move, hit => {
                if (hit.Dash.Downward) return;
                move.Confirm(Mark.Dash);
                play.Contacts.FollowSlash(move, hit, static (attempt, delay, turned) =>
                    attempt.Complete(turned ? "Turnaround slash" : "Forward slash",
                        new(Measure.Time(Metric.Slash, delay)), variant: turned ? 0 : 1));
            });
        });
}
