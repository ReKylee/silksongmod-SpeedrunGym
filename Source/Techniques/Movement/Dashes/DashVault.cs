using SpeedrunGym.Sequences;
using static SpeedrunGym.Sequences.Feedback;
using static SpeedrunGym.Inputs.Moves;

namespace SpeedrunGym.Techniques.Movement;

internal static class DashVault {
    internal static readonly Pattern<Game.Vault> Sequence = Vault
        .Where(vault => vault.FromDash)
        .Where(vault => !vault.ClamberBlocked && !vault.OnConveyor,
            otherwise: vault => new Blocked(vault.ClamberBlocked
                ? "Vaulting is blocked here." : "The conveyor blocked the vault."));

    internal static readonly Technique Definition = new(
        "vault", "Mantle skip", Category.Movement, "Dashes", "prompt_swiftstep",
        [new(Sequence)],
        "Dash into a low ledge to clear it without jumping.",
        "Clear the ledge with both feet.") {
        Aliases = "Dash vault"
    };
}
