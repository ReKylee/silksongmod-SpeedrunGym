using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique Vault = new(
        "vault", "Mantle skip", Category.Movement, "Dashes", "prompt_swiftstep",
        Watch.None, order: 90,
        variations: [Line(At(Mark.Ready, Cue("approach low ledge")), EndDash)],
        description: "Dash into a low ledge to clear it without jumping.",
        target: "Clear the ledge with both feet.", aliases: "Dash vault",
        compose: static (play, move) => {
            var vault = play.Jumps.Vault;
            play.Jumps.Configuring += () => vault.Enabled |= move.Active;
            vault.Approached += () => move.Confirm(Mark.Ready);
            vault.Cancelled += move.Cancel;
            vault.Lifted += clearance => {
                if (clearance is not { } height) {
                    move.Complete("Mantle skip confirmed");
                    return;
                }
                bool cleared = height >= 0;
                if (!cleared) move.Confirm(Mark.Finish);
                move.Report(cleared ? Verdict.Good : Verdict.Almost,
                    cleared ? "Ledge cleared" : "Approach the ledge slightly higher.", new(new Measure(Metric.Distance, height)));
            };
            vault.Blocked += (face, mantled) => {
                bool blocked = face.Kind is Barrier.Blocked or Barrier.Conveyor or Barrier.Clamber or Barrier.Body;
                string cue = face.Kind switch {
                    Barrier.Low => "Approach the ledge slightly higher.",
                    Barrier.High => "Approach lower to meet the ledge.",
                    Barrier.Overhang => "Approach higher to clear the overhang.",
                    Barrier.Short when mantled && face.Accelerating => "Dash earlier to reach the ledge.",
                    Barrier.Short => "Dash closer to the ledge.",
                    Barrier.Conveyor => "This conveyor blocks the vault.",
                    Barrier.Clamber => "Vaulting is blocked here.",
                    Barrier.Body => "An obstacle blocks the vault at body height.",
                    _ => "This ledge blocks the vault.",
                };
                move.Report(blocked ? Verdict.Observed : Verdict.Missed, cue,
                    new(face.Gap is { } distance ? new Measure(Metric.Distance, distance) : null));
            };
        });
}
