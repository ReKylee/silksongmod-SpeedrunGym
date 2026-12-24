using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Techniques.Movement;

internal static class Vault {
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
            .Finish("Mantle skip confirmed");
        vault.On(dash.VaultBlocked, hit => vault.Report(Verdict.Observed, hit switch {
            Barrier.Conveyor => "This conveyor blocks the vault.",
            Barrier.Clamber => "Vaulting is blocked here.",
            _ => "An obstacle blocks the vault at body height."
        }));
    }
}
