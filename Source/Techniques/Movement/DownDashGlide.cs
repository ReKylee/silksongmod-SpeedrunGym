using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Techniques.Movement;

internal static class DownDashGlide {
    internal static void Define(PracticeSession session, Step<bool> pogoHit) {
        var input = session.Inputs;
        var glide = session.Movement("down-dash-glide", "Down dash glide")
            .Group("Pogos", TechniqueIcon.Cloak)
            .Name("Down Dash Glide (DDG)")
            .Describe("Dash down after a pogo hit for a brief burst of speed along the floor.")
            .Target("Hit with the pogo, then dash downward.")
            .Resources(
                MovementGuide("down-dash-glide-ddg"),
                MovementClip("Glide between pogos", "ddg.gif"),
                MovementClip("Down dash", "ddg-slow.gif", "Slow motion"))
            .Sequence(timeoutMs: 1200);
        glide.From(pogoHit)
            .Then(input.DownDash, Ability.DownDash, Press(input.Down), With(input.Dash))
            .Duration().Finish("Down dash after pogo");
    }
}
