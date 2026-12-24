using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Practice.Sequences.DashSequences;

namespace SpeedrunGym.Techniques.Combat;

internal static class NeedleReset {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var reset = session.Combat("needle-reset", "Needle dash reset")
            .Group("Needle", "prompt_nail_art")
            .Name("Nail dash resets")
            .Describe("Air dash to cancel the first swing. A short jump lets you land sooner and dash again.")
            .Target("Swing on the first frame the dash allows.")
            .Aliases("Slash dash slash Nail dash canceling")
            .Resources(
                CombatGuide("nail-dash-resets"),
                CombatClip("Air reset", "nail-dash-reset.gif"),
                CombatClip("Low jump reset", "nail-jump-dash.gif"),
                CombatClip("Low jump reset", "nail-jump-dash-slow.gif", "Slow motion"),
                Video(21, 34));
        Define(reset.Route("air", "Air", timeoutMs: 1500), true);
        Define(reset.Route("low-jump", "Low jump", timeoutMs: 1500), false);

        void Define(Sequence route, bool airborne) {
            double deadline = 0;
            bool resetEarly = false, late = false;
            if (airborne) route.When(input.Jump.Performed);
            route.Start(input.Needle).If(swing => swing.Airborne == airborne)
                .Do(swing => {
                    deadline = swing.Time.Seconds + swing.Cooldown;
                    route.Entry!.Hint = "Swing registered. Waiting for an air dash.";
                });
            if (!airborne) route.Then(input.Jump.Performed, Press(input.Jump, "short"));
            var dash = route.Then(input.Dash.Performed)
                .If(move => {
                    if (move.Airborne && !input.Attack.Timing.Active) return true;
                    route.Cancel();
                    return false;
                }).Do(move => {
                    resetEarly = move.Reset;
                    late = move.Cooldown <= 0 && deadline <= move.Time.Seconds;
                    if (move.Cooldown > 0) deadline = move.Time.Seconds + move.Cooldown;
                    route.Entry!.Hint = "Air dash registered. Waiting for the next swing.";
                }).Await(input.Attack.Timing);
            dash.Then(input.Attack.Performed).Time(SecondSlash, SecondSlashCue)
                .Do(swing => {
                    if (resetEarly || swing.Time.Seconds < deadline) route.Complete("Reset confirmed", "Reset");
                    else if (late) route.Report(Verdict.Almost, "Dash sooner after the first attack.", compact: "Dash sooner");
                    else route.Report(Verdict.Observed, "Air dash between swings");
                });
            if (!airborne) route.Note("repeat");
            route.CancelOn(session.Interrupted);
            route.CancelOn(input.Harpoon.Performed);
            route.CancelOn(input.SprintAttack);
            route.TimedOut = () => {
                if (route.Has(dash)) route.Report(route.Requested ? Verdict.Missed : Verdict.Almost,
                    route.Requested ? "Repress Attack after the dash." : "Attack again after the dash.", compact: "Attack again");
            };
        }
    }
}
