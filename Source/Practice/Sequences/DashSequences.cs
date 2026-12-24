using SpeedrunGym.Attempts;
using SpeedrunGym.Gameplay;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Practice.Sequences;

internal static class DashSequences {
    internal static readonly Metric DashDelay = new("Dash");
    internal static readonly Metric SlashDelay = new("Slash");
    internal static readonly Metric SecondSlash = new("Second slash");
    internal const string SlashCue = "Slash sooner after the dash.";
    internal const string SecondSlashCue = "Swing sooner after the dash.";

    internal static void SprintLeadIn(this Sequence sequence, PracticeSession session) {
        var input = session.Inputs;
        sequence.When(input.SprintStarted).If(_ => !sequence.Running);
        sequence.On(input.SprintStopped, _ => {
            if (!sequence.Running) sequence.Cancel();
        });
    }

    internal static Step<DashMove> SprintCancel(this PracticeSession session) {
        var input = session.Inputs;
        var sequence = session.Sequence(timeoutMs: 1200);
        sequence.SprintLeadIn(session);
        sequence.Start(input.SprintAttack).Await(input.Dash.Timing);
        sequence.When(input.Dash.Released).If(_ => sequence.Running);
        sequence.CancelOn(session.Interrupted);
        var cancel = sequence.Then(input.ForwardDash, Press(input.Dash, "tap"))
            .If(dash => dash.Grounded);
        sequence.On(input.Jump.Performed, _ => sequence.Cancel());
        return cancel;
    }

    internal static Step<bool> PogoContact(this PracticeSession session) {
        var input = session.Inputs;
        var sequence = session.Sequence(timeoutMs: 1200);
        sequence.When(input.Jump.Performed);
        sequence.When(input.Pogo);
        sequence.CancelOn(session.Interrupted);
        sequence.CancelOn(session.Landed);
        sequence.CancelOn(input.Harpoon.Performed);
        return sequence.Start(session.PogoHit, Note("hit"));
    }

    internal static Step<Tick> Clawline(this PracticeSession session) =>
        session.Sequence().Start(session.Inputs.Harpoon.Performed)
            .Until(session.Interrupted)
            .Until(session.Landed);

    internal static Step<Swing> SlashAfterDash(this Step<DashMove> dash, PracticeSession session, Metric metric,
        string correction, bool? turn = null, int withinMs = 0) {
        var input = session.Inputs;
        var sequence = dash.Sequence;
        bool facing = false;
        if (turn.HasValue) dash.Do(move => facing = move.FacingRight);
        var slash = dash.Await(input.Attack.Timing, withinMs)
            .Then(input.SideSlash, turn == true ? [Press(input.Move, "turn"), With(input.Attack)] : [])
            .If(MatchesFacing)
            .Time(metric, correction);
        sequence.On(input.VerticalSlash, swing => {
            if (sequence.Has(dash) && !sequence.Has(slash) && MatchesFacing(swing))
                sequence.Report(Verdict.Almost, "Slash horizontally after the dash.", compact: "Slash sideways");
        });
        return slash;

        bool MatchesFacing(Swing swing) {
            if (!turn.HasValue || (swing.FacingRight != facing) == turn.Value) return true;
            sequence.Cancel();
            return false;
        }
    }
}
