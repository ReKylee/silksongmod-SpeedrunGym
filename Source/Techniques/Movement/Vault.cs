using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Techniques.Movement;

internal static class Vault {
    private static readonly Metric Clearance = new("Clearance", MetricFormat.Units);
    private static readonly Metric Distance = new("Distance", MetricFormat.Units);

    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var dash = session.Vaults;
        var vault = session.Movement("vault", "Mantle skip")
            .Group("Dashes", TechniqueIcon.SwiftStep)
            .Describe("Dash into a low ledge to clear it without jumping.")
            .Target("Clear the ledge with both feet.")
            .Aliases("Dash vault")
            .Sequence();

        vault.Start(dash.VaultApproach, Note("approach low ledge"))
            .Until(dash.VaultCancelled)
            .Then(dash.Vaulted, Press(input.Dash))
            .Do(margin => {
                if (margin is { } clearance) {
                    vault.Measure(new(Clearance, clearance));
                    vault.Report(clearance >= 0 ? Verdict.Good : Verdict.Almost,
                        clearance >= 0 ? "Ledge cleared" : "Approach the ledge slightly higher.");
                }
                else vault.Report(Verdict.Observed, "Mantle skip confirmed");
            });
        vault.On(dash.VaultBlocked, obstacle => {
            if (obstacle.Kind == Barrier.Wall) return;
            var verdict = obstacle.Kind is Barrier.Blocked or Barrier.Conveyor or Barrier.Clamber or Barrier.Body
                ? Verdict.Observed : Verdict.Missed;
            string cue = obstacle.Kind switch {
                Barrier.Low => "Approach the ledge slightly higher.",
                Barrier.High => "Approach lower to meet the ledge.",
                Barrier.Overhang => "Approach higher to clear the overhang.",
                Barrier.Short when obstacle.Accelerating => "Dash earlier to reach the ledge.",
                Barrier.Short => "Dash closer to the ledge.",
                Barrier.Conveyor => "This conveyor blocks the vault.",
                Barrier.Clamber => "Vaulting is blocked here.",
                Barrier.Body => "An obstacle blocks the vault at body height.",
                _ => "This ledge blocks the vault."
            };
            var data = obstacle.Gap is { } gap ? new Measurements(new Measurement(Distance, gap)) : default;
            vault.Report(verdict, cue, data);
        });
    }
}
