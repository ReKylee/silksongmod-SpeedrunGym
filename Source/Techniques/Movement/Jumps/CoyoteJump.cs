using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;
using static SpeedrunGym.Techniques.Resource;
using Control = SpeedrunGym.Game.Control;

namespace SpeedrunGym.Techniques.Movement;

internal static class CoyoteJump {
    internal static readonly Pattern<Game.Jump> Sequence = Jump.Where(jump => jump.UsedLedgeGrace) with {
        Prompts = [.. Dash.Prompts, Control.Jump.Buffer, new(null, "leave the ledge")],
        Feedback = jump => jump.TimeOffLedge is { } time ? [new Duration("Time off ledge", time)] : []
    };

    internal static readonly Technique Definition = new(
        "coyote-jump", "Coyote jump", Category.Movement, "Jumps", "Hornet_Double_Jump_Prompt",
        [new(Sequence)],
        "Walk off the ledge and jump immediately, or buffer Jump as your dash reaches the edge.",
        "Leave the ledge before the ground jump starts.") {
        Name = "Coyote Jumps",
        Resources = [
            MovementGuide("coyote-jumps"),
            MovementClip("Ledge jump", "coyote-jump.gif"),
            MovementClip("Takeoff", "coyote-jump-slow.gif", "Slow motion"),
        ]
    };
}
