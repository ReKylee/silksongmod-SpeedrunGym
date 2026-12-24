using SpeedrunGym.Combat;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique PogoDashThrough = new(
        "pogo-dash-through", "Pogo dash through", Category.Movement, "Pogos", "prompt_hornet_needle_throw",
        Watch.None, order: 130,
        variations: [Variant("pogo", "Pogo", [.. PogoThrough, EndDash]),
            Variant("clawline", "Clawline", Clawline, Hit, EndDash)],
        description: "Dash through the enemy during the brief protection after a hit.",
        target: "Dash horizontally as soon as the pogo or Clawline connects.",
        name: "Pogo / Clawline Dashing through enemies",
        aliases: "Dash throughs Harpoon",
        resources: [
            MovementGuide("pogo--clawline-dashing-through-enemies"),
            MovementClip("Pogo", "pogo-dash-through.gif"),
            MovementClip("Clawline", "clawline-dash-through.gif"),
            Video(26, 53),
        ],
        compose: static (play, move) => {
            Through(play.Contacts.Pogo, 0, "Protected pogo dash");
            Through(play.Contacts.Clawline, 1, "Protected Clawline dash");

            void Through(ContactRoute route, int variant, string message) {
                route.AfterDash(move, hit => {
                    if (hit.Dash.Downward || !hit.Connected) return;
                    if (hit.ProtectedAtDash) {
                        move.Report(Verdict.Good, message, variant: variant);
                        return;
                    }
                    move.Confirm(Mark.Finish, variant);
                    if (hit.ProtectedAtHit) move.Report(Verdict.Almost, "Dash sooner after the hit.", compact: "Dash sooner");
                    else move.Report(Verdict.Observed, "No hit protection recorded");
                }, variant);
            }
        });
}
