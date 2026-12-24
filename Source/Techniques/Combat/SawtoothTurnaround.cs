using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SawtoothTurnaround = new(
        "sawtooth-turnaround", "Circlet turnaround", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        Watch.None, order: 150,
        variations: [Line(At(Mark.Ready, Cue("face away")), Jump, At(Mark.Effect, Hold(Control.Jump)), Together(Mark.Turn, Turn, Press(Control.Attack)))],
        description: "Hit with both circlet sides and the needle.",
        target: "Both circlet sides and the needle damage one target.",
        name: "Sawtooth turn-arounds",
        requires: Requirement.CircletTurnaround,
        resources: [
            CombatGuide("sawtooth-turn-arounds"),
            CombatClip("Choir Clapper", "sawtooth-turn-arounds.gif"),
        ],
        compose: static (play, move) => {
            var circlet = play.Circlet;
            circlet.WatchCloak(move, CircletWatch.Turn);
            circlet.TurnWithSwing += () => move.Confirm(Mark.Turn);
            circlet.Finished += slash => {
                if (!move.Active || !slash.Turned) {
                    move.Cancel();
                    return;
                }
                if (play.Capabilities.CircletTurnaround != Support.Supported) {
                    slash.Match(move, MatchKind.Turn, Verdict.Observed, play.Capabilities.CircletTurnaround == Support.Unsupported
                        ? "Extra turnaround hit patched on this version"
                        : "Turnaround hit unverified on this version");
                    return;
                }
                if (slash.Hits.CircletDamage == 0) {
                    slash.Miss(move, MatchKind.Turn);
                    return;
                }
                bool full = slash.Hits.SameTarget(Strike.Left | Strike.Right | Strike.Needle);
                slash.Match(move, MatchKind.Turn, full ? Verdict.Good : Verdict.Almost,
                    full ? "Both sides and needle connected"
                    : slash.Hits.SameTarget(Strike.Left | Strike.Right) ? "Add the needle follow-up."
                    : "Turn while the slash is active.");
            };
        });
}
