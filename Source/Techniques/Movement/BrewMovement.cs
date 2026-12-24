using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique BrewMovement = new(
        "brew-movement", "Brew movement", Category.Movement, "Tools", "Flea Brew",
        Watch.None, order: 150,
        variations: [Line(Dash, Jump.On(Mark.Jump), At(Mark.Cast, Press(Control.QuickCast, "Brew")).On(Mark.Cast),
            At(Mark.Burst, Cue("drink")).On(Mark.Burst), EndDash.On(Mark.Dash))],
        description: "Drink Flea Brew just before a room transition to spend less time standing still.",
        target: "Finish the brew before landing.",
        name: "Flea Brew / Trans-Brews",
        showDuringTransition: true,
        resources: [
            MovementGuide("flea-brew--trans-brews"),
            MovementClip("Brew during a transition", "trans-brew.gif"),
        ],
        compose: static (play, move) => {
            var air = play.Air;
            var brew = move.Chain(1200);
            air.Brew.Add(brew);
            air.Dashed += (dash, _) => {
                if (!move.Active || dash.Downward) return;
                if (brew.Accept(Mark.Dash, dash.Time)) brew.Reset();
                else {
                    brew.Begin(dash.Time);
                    move.Confirm(Mark.Dash);
                }
            };
            air.Jumped += now => brew.Accept(Mark.Jump, now);
            air.Landed += () => {
                if (brew.Remaining is Mark.Cast or Mark.Burst) brew.Reset();
            };
            air.Drinking += now => {
                if (!move.Active) return;
                // The brew itself can be practised without the approach.
                if (!brew.Accept(Mark.Cast, now)) brew.Begin(now, Mark.Cast);
            };
            air.Consumed += now => {
                if (brew.Accept(Mark.Burst, now)) move.Report(Verdict.Observed, "Airborne brew completed");
            };
        });
}
