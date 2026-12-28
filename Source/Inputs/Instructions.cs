using SpeedrunGym.Game;
using SpeedrunGym.Sequences;

namespace SpeedrunGym.Inputs;

internal static class Instructions {
    extension(Control control) {
        internal Prompt Press => new(control);
        internal Prompt Hold => new(control, control is Control.Axis axis
            ? $"{axis.Negative.Label} or {axis.Positive.Label}" : null, "hold");
        internal Prompt Release => new(control, control is Control.Axis axis
            ? $"{axis.Negative.Label} and {axis.Positive.Label}" : null, "release");
        internal Prompt Buffer => new(control, Verb: "buffer");
        internal Prompt[] ReleaseAndTap => [control.Release, new(control, Verb: "tap")];
        internal Prompt Short => new(control, Verb: "short");
    }

    extension(Control.Axis axis) {
        internal Prompt Turn => new(axis, "", "turn");
        internal Prompt Resume => new(axis, "moving", "resume");
    }
}
