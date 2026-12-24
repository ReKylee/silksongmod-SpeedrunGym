using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using SpeedrunGym.Practice.Sequences;
using static SpeedrunGym.Inputs.Prompt;
using static SpeedrunGym.Practice.Sequences.CircletPractice;

namespace SpeedrunGym.Techniques.Combat;

internal static class SawtoothRetrigger {
    internal static void Define(CircletPractice circlet) {
        var session = circlet.Session;
        var input = session.Inputs;
        var strikes = session.Circlet;
        const int reopenMs = 1200;
        var repeat = session.Combat("sawtooth-retrigger", "Circlet retrigger")
            .Group(GroupName, Icon)
            .Describe("Open the cloak again once the previous slash has ended.")
            .Target("Hit with the second cloak slash.")
            .Route(requires: Cloak, timeoutMs: reopenMs);

        repeat.Start(strikes.StrikeStarted, Note("cloak strike")).If(hit => !hit.DoubleJump && !Reopened(hit))
            .Until(session.Landed)
            .Until(strikes.StrikeRejected)
            .Then(strikes.CloakReleased, Release(input.Jump))
            .Then(strikes.CloakReady, Note("slash ends"))
            .Then(strikes.StrikeStarted, Hold(input.Jump)).If(Reopened);
        repeat.On(strikes.StrikeStarted, hit => {
            if (hit.DoubleJump) repeat.Cancel();
        });
        repeat.On(strikes.ReopenBlocked, gap => repeat.Report(Verdict.Almost, "Wait for the previous slash to end.",
            new(Measure.Time(Composition.ReleaseGap, gap))));
        repeat.On(strikes.StrikeEnded, hit => {
            if (!Reopened(hit)) return;
            repeat.Measure(Measure.Time(Composition.ReleaseGap, hit.Reopen));
            circlet.Damage(repeat, hit, SkillMatch.Timing, "Retrigger connected");
        });

        static bool Reopened(CircletStrike hit) => hit.Reopen is { Milliseconds: <= reopenMs };
    }
}
