using SpeedrunGym.Inputs;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique SawtoothFloat = new(
        "sawtooth-float", "Float circlet", Category.Combat, "Sawtooth Circlet", "Brolly Spike",
        Watch.None, order: 120,
        variations: [Line(At(Mark.Effect, Hold(Control.Jump, "open cloak")))],
        description: "Open the cloak with Circlet equipped. An available double jump may trigger first.",
        target: "Hit the target with the cloak slash.",
        compose: static (play, move) => {
            play.Circlet.WatchHit(move, Mark.Effect, static slash => !slash.DoubleJump);
        });
}
