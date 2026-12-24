using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Practice.Sequences;

internal static class DashSequences {
    internal static readonly Metric DashDelay = new("Dash");
    internal static readonly Metric SlashDelay = new("Slash");
    internal static readonly Metric SecondSlash = new("Second slash");
    internal const string SlashCue = "Slash sooner after the dash.";
    internal const string SecondSlashCue = "Swing sooner after the dash.";

    internal static void SprintLeadIn(this Sequence route, PracticeSession session) {
        var input = session.Inputs;
        route.When(input.SprintStarted).If(_ => !route.Running);
        route.On(input.SprintStopped, _ => {
            if (!route.Running) route.Cancel();
        });
    }

    internal static Step<DashMove> SprintCancel(this PracticeSession session) {
        var input = session.Inputs;
        var route = session.Sequence(timeoutMs: 1200);
        route.SprintLeadIn(session);
        route.Start(input.SprintAttack).Await(input.Dash.Timing);
        route.When(input.Dash.Released).If(_ => route.Running);
        route.CancelOn(session.Interrupted);
        var cancel = route.Then(input.ForwardDash, Press(input.Dash, "tap"))
            .If(dash => dash.Grounded);
        route.On(input.Jump.Performed, _ => route.Cancel());
        return cancel;
    }

    internal static Step<bool> PogoContact(this PracticeSession session) {
        var input = session.Inputs;
        var route = session.Sequence(timeoutMs: 1200);
        route.When(input.Jump.Performed);
        route.When(input.Pogo);
        route.CancelOn(session.Interrupted);
        route.CancelOn(session.Landed);
        route.CancelOn(input.Harpoon.Performed);
        return route.Start(session.PogoHit, Note("hit"));
    }

    internal static Step<Tick> Clawline(this PracticeSession session) =>
        session.Sequence().Start(session.Inputs.Harpoon.Performed)
            .Until(session.Interrupted)
            .Until(session.Landed);

    internal static Step<Swing> SlashAfterDash(this Step<DashMove> dash, PracticeSession session, Metric metric,
        string correction, bool? turn = null, int withinMs = 0) {
        var input = session.Inputs;
        var route = dash.Route;
        bool facing = false;
        if (turn.HasValue) dash.Do(move => facing = move.FacingRight);
        var slash = dash.Await(input.Attack.Timing, withinMs)
            .Then(input.SideSlash, turn == true ? [Press(input.Move, "turn"), With(input.Attack)] : [])
            .If(MatchesFacing)
            .Time(metric, correction);
        route.On(input.VerticalSlash, swing => {
            if (route.Has(dash) && !route.Has(slash) && MatchesFacing(swing))
                route.Report(Verdict.Almost, "Slash horizontally after the dash.", compact: "Slash sideways");
        });
        return slash;

        bool MatchesFacing(Swing swing) {
            if (!turn.HasValue || (swing.FacingRight != facing) == turn.Value) return true;
            route.Cancel();
            return false;
        }
    }
}
