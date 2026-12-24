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
            .Group("Dashes", "prompt_swiftstep")
            .Name("Jump dashing")
            .Describe("Use a low air dash so landing refreshes the next dash.")
            .Target("Jump and dash together, or dash on the first allowed update.")
            .Resources(
                MovementGuide("jump-dashing"),
                MovementClip("Low air dash", "jump-dashing.gif"));
        Define(jumpDash.Route("sequential", "Sequential", timeoutMs: 1500), false);
        Define(jumpDash.Route("together", "Together", timeoutMs: 1500), true);

        void Define(Sequence route, bool together) {
            route.Start(input.Jump.Performed).If(jump => !jump.Sprint && jump.Together == together).Await(input.Dash.Timing);
            route.Then(input.Dash.Performed, together ? With(input.Dash) : Press(input.Dash)).If(dash => dash.Airborne)
                .Time(DashSequences.DashDelay, "Dash sooner after jumping.")
                .Finish("Jump dash confirmed");
            route.Note("land and repeat");
            route.CancelOn(input.Attack.Performed);
            route.CancelOn(session.Interrupted);
            route.CancelOn(input.Harpoon.Performed);
            route.On(session.Landed, _ => Miss());
            route.TimedOut = Miss;

            void Miss() {
                if (route.Requested) route.Report(Verdict.Missed, "Press Jump and Dash together.");
                else route.Cancel();
            }
        }
    }
}
