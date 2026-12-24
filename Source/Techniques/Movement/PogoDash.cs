using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class PogoDash {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var route = session.Movement("pogo-dash", "Pogo dash")
            .Group("Pogos", "prompt_nail_art")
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
            .Route(requires: Ability.Downspike, timeoutMs: 1500);

        route.When(input.SprintStarted);
        route.Start(input.Jump.Performed).If(jump => jump.Sprint).Await(input.DownAttack);
        route.When(input.Dash.Released).If(_ => route.Running);
        var pogo = route.Then(input.Pogo)
            .Time(new Metric("Pogo"), "Start the pogo sooner.").Await(input.Dash.Timing);
        route.Then(input.Dash.Performed).Time(DashSequences.DashDelay, "Repress Sprint as the pogo ends.").Finish("Pogo dash chained");
        route.CancelOn(session.Interrupted);
        route.On(session.Landed, _ => {
            if (route.Has(pogo)) route.SetTimeout(400);
            else Miss();
        });
        route.TimedOut = Miss;

        void Miss() {
            if (!route.Requested) route.Cancel();
            else route.Report(Verdict.Missed, route.Has(pogo) ? "Repress Sprint as the pogo finishes."
                : input.Dash.Held ? "Release Sprint before the down attack." : "Press Down and Attack sooner.");
        }
    }
}
