using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class DashBind {
    internal static void Define(PracticeSession session) {
        var input = session.Inputs;
        var bind = session.Movement("dash-bind", "Dash bind")
            .Group("Dashes", TechniqueIcon.SilkHeart)
            .Name("Dash Bind Stalling")
            .Describe("Bind just after an air dash to keep moving forward without losing height.")
            .Target("Start binding after the dash while still airborne.")
            .Resources(
                MovementGuide("dash-bind-stalling"),
                MovementClip("Coyote jump into bind", "bind-dash-stalling.gif"))
            .Sequence(timeoutMs: 1200);
        bind.Start(input.ForwardDash, Press(input.Dash)).If(dash => dash.Airborne && !dash.Binding)
            .Until(session.Landed)
            .Then(input.Cast.Performed, Hold(input.Cast))
            .Duration().Finish("Air bind confirmed");
    }
}
