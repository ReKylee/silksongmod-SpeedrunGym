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
            .Group("Needle", TechniqueIcon.Needle)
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
        Define(reset.Sequence("air", "Air", timeoutMs: 1500), true);
        Define(reset.Sequence("low-jump", "Low jump", timeoutMs: 1500), false);

        void Define(Sequence sequence, bool airborne) {
            double deadline = 0;
            bool resetEarly = false, late = false;
            if (airborne) sequence.When(input.Jump.Performed, Press(input.Jump));
            sequence.Start(input.Needle, Press(input.Attack)).If(swing => swing.Airborne == airborne)
                .Do(swing => {
                    resetEarly = false;
                    late = false;
                    deadline = swing.Time.Seconds + swing.Cooldown;
                    sequence.Technique!.Hint = "Swing registered. Waiting for an air dash.";
                });
            if (!airborne) sequence.Then(input.Jump.Performed, Press(input.Jump, "short"));
            var dash = sequence.Then(input.Dash.Performed, Press(input.Dash))
                .If(move => {
                    if (move.Airborne && !input.Attack.Timing.Active) return true;
                    sequence.Cancel();
                    return false;
                }).Do(move => {
                    resetEarly |= move.CooldownReset;
                    late = move.Cooldown <= 0 && deadline <= move.Time.Seconds;
                    if (move.Cooldown > 0) deadline = move.Time.Seconds + move.Cooldown;
                    sequence.Technique!.Hint = "Air dash registered. Waiting for the next swing.";
                }).Await(input.Attack.Timing);
            sequence.On(input.AttackCooldownReset, _ => {
                if (sequence.Running) resetEarly = true;
            });
            dash.Then(input.Attack.Performed, Press(input.Attack)).Time(SecondSlash, SecondSlashCue)
                .Do(swing => {
                    if (resetEarly || swing.Time.Seconds < deadline) sequence.Complete("Reset confirmed", "Reset");
                    else if (late) sequence.Report(Verdict.Almost, "Dash sooner after the first attack.", compact: "Dash sooner");
                    else sequence.Report(Verdict.Observed, "Air dash between swings");
                });
            if (!airborne) sequence.Note("repeat");
            sequence.CancelOn(session.Interrupted);
            sequence.CancelOn(input.Harpoon.Performed, Press(input.Harpoon));
            sequence.CancelOn(input.SprintAttack, Press(input.Attack));
            sequence.TimedOut = () => {
                if (sequence.Has(dash)) sequence.Report(sequence.Requested ? Verdict.Missed : Verdict.Almost,
                    sequence.Requested ? "Repress Attack after the dash." : "Attack again after the dash.", compact: "Attack again");
            };
        }
    }
}
