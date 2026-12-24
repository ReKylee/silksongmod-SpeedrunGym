using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Combat;

internal static class TripleHit {
    internal static Sequence Define(PracticeSession session, Step<DashMove> cancelDash, Sequence pair) {
        var input = session.Inputs;
        var triple = session.Combat("triple-hit", "Triple hit")
            .Group("Needle", TechniqueIcon.Needle)
            .Describe("Cancel a sprint attack with a dash. Tap Jump just before the second slash, then air dash low and slash sideways.")
            .Target("Swing as soon as each dash allows.")
            .Aliases("Triple hits")
            .Resources(Video(28, 37))
            .Sequence(timeoutMs: DashSequences.ComboWindowMs);
        var cancel = triple.From(cancelDash).Await(input.Attack.Timing);
        var middle = cancel.Then(input.SideSlash, Press(input.Jump, "short"), With(input.Attack))
            .Together(input.Jump.Performed, Press(input.Jump))
            .Time(new Metric("Middle slash"), "Swing sooner as you jump.");
        var air = middle.Then(input.ForwardDash, Press(input.Dash)).If(dash => dash.Airborne);
        air.SlashAfterDash(session, new Metric("Final slash"), "Slash sooner after the air dash.")
            .Finish("Three swings registered", "Triple hit");
        triple.TimedOut = () => {
            if (triple.Has(air)) triple.Report(Verdict.Missed, "Slash sideways after the air dash.");
            else if (triple.Has(middle)) triple.Report(Verdict.Missed, "Dash forward in the air.");
            else if (middle.HasPartner) triple.Report(Verdict.Missed, "Slash sideways as you jump.");
            else if (middle.HasValue && !pair.Tracked) triple.Report(Verdict.Missed, "Jump with the second slash.");
        };
        triple.On(session.Landed, _ => {
            if (triple.Has(middle) || middle.HasPartner) triple.Cancel();
        });
        return triple;
    }
}
