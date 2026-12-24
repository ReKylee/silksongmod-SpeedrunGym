using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class PogoDash {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var sequence = session.Movement("pogo-dash", "Pogo dash")
            .Group("Pogos", TechniqueIcon.Needle)
            .Name("Pogo Dashing")
            .Describe("Buffer each transition. Release Sprint only for the pogo.")
            .Target("Start the pogo and next dash as soon as each becomes available.")
            .Aliases("Dive dashing Wave dashing")
            .EnabledByDefault()
            .Resources(
                MovementGuide("pogo-dashing--dive-dashing--wave-dashing"),
                MovementClip("Pogo dash chain", "pogo-dashing.gif"),
                MovementClip("Sprint release", "pogo-dashing-slow.gif", "Slow motion"),
                Video(20, 33))
            .Sequence(requires: Ability.Downspike, timeoutMs: 1500);

        sequence.When(input.SprintStarted, Hold(input.Dash));
        sequence.Start(input.Jump.Performed, Press(input.Jump)).If(jump => jump.Sprint).Await(input.DownAttack);
        sequence.When(input.Dash.Released, Release(input.Dash)).If(_ => sequence.Running);
        var pogo = sequence.Then(input.Pogo, Press(input.Down), With(input.Attack))
            .Time(new Metric("Pogo"), "Start the pogo sooner.").Await(input.Dash.Timing);
        sequence.Then(input.Dash.Performed, Press(input.Dash))
            .Time(DashSequences.DashDelay, "Repress Sprint as the pogo ends.").Finish("Pogo dash chained");
        sequence.CancelOn(session.Interrupted);
        sequence.On(session.Landed, _ => {
            if (sequence.Has(pogo)) sequence.SetTimeout(400);
            else Miss();
        });
        sequence.TimedOut = Miss;

        void Miss() {
            if (!sequence.Requested) sequence.Cancel();
            else sequence.Report(Verdict.Missed, sequence.Has(pogo) ? "Repress Sprint as the pogo finishes."
                : input.Dash.Held ? "Release Sprint before the down attack." : "Press Down and Attack sooner.");
        }
    }
}
