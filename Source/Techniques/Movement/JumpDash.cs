using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class JumpDash {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var jumpDash = session.Movement("jump-dash", "Jump dash")
            .Group("Dashes", TechniqueIcon.SwiftStep)
            .Name("Jump dashing")
            .Describe("Use a low air dash so landing refreshes the next dash.")
            .Target("Jump and dash together, or dash on the first allowed update.")
            .Resources(
                MovementGuide("jump-dashing"),
                MovementClip("Low air dash", "jump-dashing.gif"));
        Define(jumpDash.Sequence("sequential", "Sequential", timeoutMs: 1500), false);
        Define(jumpDash.Sequence("together", "Together", timeoutMs: 1500), true);

        void Define(Sequence sequence, bool together) {
            sequence.Start(input.Jump.Performed, Press(input.Jump))
                .If(jump => !jump.Sprint && jump.Together == together).Await(input.Dash.Timing);
            sequence.Then(input.Dash.Performed, together ? With(input.Dash) : Press(input.Dash)).If(dash => dash.Airborne)
                .Time(DashSequences.DashDelay, "Dash sooner after jumping.")
                .Finish("Jump dash confirmed");
            sequence.Note("land");
            sequence.Note("repeat");
            sequence.CancelOn(input.Attack.Performed, Press(input.Attack));
            sequence.CancelOn(session.Interrupted);
            sequence.CancelOn(input.Harpoon.Performed, Press(input.Harpoon));
            sequence.On(session.Landed, _ => Miss());
            sequence.TimedOut = Miss;

            void Miss() {
                if (sequence.Requested) sequence.Report(Verdict.Missed, "Press Jump and Dash together.");
                else sequence.Cancel();
            }
        }
    }
}
