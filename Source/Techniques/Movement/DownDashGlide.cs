using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Practice.Resource;

namespace SpeedrunGym.Techniques.Movement;

internal static class DownDashGlide {
    internal static void Define(PracticeSession session, Step<bool> pogoHit) {
        var input = session.Inputs;
        var glide = session.Movement("down-dash-glide", "Down dash glide")
            .Group("Pogos", "prompt_hornet_umbrella")
            .Name("Down Dash Glide (DDG)")
            .Describe("Dash down after a pogo hit for a brief burst of speed along the floor.")
            .Target("Hit with the pogo, then dash downward.")
            .Resources(
                MovementGuide("down-dash-glide-ddg"),
                MovementClip("Glide between pogos", "ddg.gif"),
                MovementClip("Down dash", "ddg-slow.gif", "Slow motion"))
            .Sequence(timeoutMs: 1200);
        glide.From(pogoHit)
            .Then(input.DownDash)
            .Duration().Finish("Down dash after pogo");
    }
}
