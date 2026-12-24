using SpeedrunGym.Attempts;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class PogoDashThrough {
    internal static void Define(PracticeSession session, Step<bool> pogoHit, Step<Tick> clawline) {
        var input = session.Inputs;
        var through = session.Movement("pogo-dash-through", "Pogo dash through")
            .Group("Pogos", TechniqueIcon.Clawline)
            .Name("Pogo / Clawline Dashing through enemies")
            .Describe("Dash through the enemy during the brief protection after a hit.")
            .Target("Dash horizontally as soon as the pogo or Clawline connects.")
            .Aliases("Dash throughs Harpoon")
            .Resources(
                MovementGuide("pogo--clawline-dashing-through-enemies"),
                MovementClip("Pogo", "pogo-dash-through.gif"),
                MovementClip("Clawline", "clawline-dash-through.gif"),
                Video(26, 53));
        var pogo = through.Sequence("pogo", "Pogo", timeoutMs: 1200);
        Finish(pogo, pogo.From(pogoHit), "Protected pogo dash");
        var hook = through.Sequence("clawline", "Clawline", timeoutMs: 1200);
        Finish(hook, hook.From(clawline).Then(session.ClawlineHit, Note("hit")), "Protected Clawline dash");

        void Finish(Sequence sequence, Step<bool> hit, string message) {
            bool protectedAtHit = false;
            hit.Do(protection => protectedAtHit = protection)
                .Until(input.DownDash, Press(input.Down), With(input.Dash))
                .Then(input.ForwardDash, Press(input.Dash))
                .Do(dash => {
                    if (dash.Protected) sequence.Report(Verdict.Good, message);
                    else if (protectedAtHit) sequence.Report(Verdict.Almost, "Dash sooner after the hit.", compact: "Dash sooner");
                    else sequence.Report(Verdict.Observed, "No hit protection recorded");
                });
        }
    }
}
