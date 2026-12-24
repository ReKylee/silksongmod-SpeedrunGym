using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Techniques.Instructions;
using static SpeedrunGym.Techniques.Resource;

namespace SpeedrunGym.Techniques;

internal partial class Technique {
    internal static readonly Technique DashBind = new(
        "dash-bind", "Dash bind", Category.Movement, "Dashes", "prompt_silkheart",
        Watch.None, order: 100,
        variations: [Line(Dash, At(Mark.Finish, Hold(Control.Cast)).On(Mark.Cast, Metric.Duration))],
        description: "Bind just after an air dash to keep moving forward without losing height.",
        target: "Start binding after the dash while still airborne.",
        name: "Dash Bind Stalling",
        resources: [
            MovementGuide("dash-bind-stalling"),
            MovementClip("Coyote jump into bind", "bind-dash-stalling.gif"),
        ],
        compose: static (play, move) => {
            var chain = move.Chain(1200);
            var air = play.Air;
            air.Dashed += (dash, binding) => {
                if (!move.Active) return;
                if (binding || dash.Downward || !dash.Airborne || dash.Grounded) {
                    chain.Reset();
                    return;
                }
                chain.Begin(dash.Time);
                move.Confirm(Mark.Dash);
            };
            air.Landed += chain.Reset;
            air.Binding.Add(chain);
            air.Bound += now => {
                if (chain.Accept(Mark.Cast, now, chain.Elapsed(now)))
                    move.RecordOutcome("Air bind confirmed", chain.Times);
                chain.Reset();
            };
        });
}
