using SpeedrunGym.Inputs;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SawtoothDoubleJump = new(
        "sawtooth-double-jump", "Double jump circlet", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        Watch.Jump, order: 130,
        variations: [Line(DoubleJump)],
        description: "Trigger Circlet with a double jump near the target.",
        target: "Deal damage with the double jump.",
        compose: static (play, move) => {
            var circlet = play.Circlet;
            circlet.WatchJump(move);
            circlet.JumpReleasedInAir += () => move.Confirm(Mark.ReleaseJump);
            circlet.WatchHit(move, Mark.DoubleJump, static slash => slash.DoubleJump);
        });
}
