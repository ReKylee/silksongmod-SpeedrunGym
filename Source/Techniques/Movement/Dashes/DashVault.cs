using System.Collections.Generic;
using SpeedrunGym.Game;
using SpeedrunGym.Inputs;
using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;

namespace SpeedrunGym.Techniques.Movement;

internal static class DashVault {
    internal static readonly Pattern<Vault> Sequence = Moves.Vault
        .Where(vault => vault.Exit is VaultExit.Landed or VaultExit.Stalled, otherwise: vault => vault.Exit switch {
            VaultExit.Mantled => new Correction("Caught the ledge.", "Dash before the mantle starts."),
            VaultExit.Unmeasured => new Blocked("Could not measure the ledge clearance."),
            VaultExit.ClamberBlocked => new Blocked("Vaulting is blocked here."),
            VaultExit.Conveyor => new Blocked("The conveyor blocked the vault."),
            _ => null
        }) with {
            Feedback = Describe
        };

    private static IReadOnlyList<Feedback> Describe(Vault vault) {
        var report = new List<Feedback>(3);
        if (vault.Clearance is { } height) {
            report.Add(new Height("Clearance", height));
            if (height < 0)
                report.Add(new Correction("Clipped the ledge.", "Approach the ledge slightly higher."));
        }
        if (vault.Exit == VaultExit.Stalled)
            report.Add(new Correction("Stopped short of the ledge.", "Dash closer to the ledge."));
        return report;
    }

    internal static readonly Technique Definition = new(
        "vault", "Mantle skip", Category.Movement, "Dashes", "prompt_swiftstep",
        [new(Sequence)],
        "Dash into a low ledge to clear it without jumping.",
        "Clear the ledge with both feet.") {
        Aliases = "Dash vault"
    };
}
