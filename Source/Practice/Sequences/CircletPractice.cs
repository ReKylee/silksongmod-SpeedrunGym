using SpeedrunGym.Gameplay;
using SpeedrunGym.Practice;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Practice.Sequences;

internal sealed class CircletPractice {
    private static readonly Metric DamageDealt = new("Damage", MetricFormat.Count);

    internal const string GroupName = "Sawtooth Circlet", Icon = "Brolly Spike";
    internal const Ability Cloak = Ability.Circlet | Ability.Cloak;
    internal const string OutOfRange = "Open the cloak closer to the target.";

    private readonly SkillResult result = new();
    internal PracticeSession Session { get; }
    internal Step<CircletStrike> OpenCloak { get; }

    internal CircletPractice(PracticeSession session) {
        Session = session;
        var cloak = session.Sequence(requires: Cloak);
        cloak.When(session.Inputs.Jump.Performed);
        OpenCloak = cloak.Start(session.Circlet.StrikeStarted, Hold(session.Inputs.Jump))
            .If(hit => !hit.DoubleJump)
            .Until(session.Landed)
            .Until(session.Circlet.StrikeRejected);
        session.Circlet.StrikeEnded.Settled += result.Publish;
    }

    internal void DirectHit(Sequence route, bool doubleJump) {
        route.On(Session.Circlet.StrikeEnded, hit => {
            if (hit.DoubleJump == doubleJump) Damage(route, hit, SkillMatch.Basic, "Circlet connected");
        });
    }

    internal void Damage(Sequence route, CircletStrike hit, SkillMatch rank, string success) {
        if (hit.Damage > 0) Score(route, hit, rank, Verdict.Good, success);
        else Miss(route, hit, rank);
    }

    internal void Miss(Sequence route, CircletStrike hit, SkillMatch rank) =>
        Score(route, hit, rank, hit.Blocked ? Verdict.Observed : Verdict.Missed,
            hit.Blocked ? "Target took no damage" : OutOfRange);

    internal void Score(Sequence route, CircletStrike hit, SkillMatch rank, Verdict verdict, string message) {
        route.Measure(new Measure(DamageDealt, hit.Damage));
        result.Offer(route, rank, verdict, message);
    }
}
