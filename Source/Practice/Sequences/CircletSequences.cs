using SpeedrunGym.Gameplay;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Practice.Sequences;

internal sealed class CircletSequences {
    private static readonly Metric DamageDealt = new("Damage", MetricFormat.Count);

    internal const string GroupName = "Sawtooth Circlet";
    internal static readonly TechniqueIcon Icon = new("Brolly Spike", tool: true);
    internal const Ability Cloak = Ability.Circlet | Ability.Cloak;
    internal const string OutOfRange = "Open the cloak closer to the target.";

    private readonly SkillResult result = new();
    internal PracticeSession Session { get; }
    internal Step<JumpLaunch> Jump { get; }
    internal Step<CircletStrike> OpenCloak { get; }

    internal CircletSequences(PracticeSession session) {
        Session = session;
        var cloak = session.Sequence(requires: Cloak);
        Jump = cloak.When(session.Inputs.Jump.Performed, Press(session.Inputs.Jump));
        OpenCloak = cloak.Start(session.Circlet.StrikeStarted, Hold(session.Inputs.Jump))
            .If(hit => !hit.DoubleJump)
            .Until(session.Landed)
            .Until(session.Circlet.StrikeRejected);
        session.Circlet.StrikeEnded.Settled += result.Publish;
    }

    internal void DirectHit(Sequence sequence, bool doubleJump) {
        sequence.On(Session.Circlet.StrikeEnded, hit => {
            if (hit.DoubleJump == doubleJump) Damage(sequence, hit, SkillMatch.Basic, "Circlet connected");
        });
    }

    internal void Damage(Sequence sequence, CircletStrike hit, SkillMatch rank, string success) {
        if (hit.Damage > 0) Score(sequence, hit, rank, Verdict.Good, success);
        else Miss(sequence, hit, rank);
    }

    internal void Miss(Sequence sequence, CircletStrike hit, SkillMatch rank) =>
        Score(sequence, hit, rank, hit.Blocked ? Verdict.Observed : Verdict.Missed,
            hit.Blocked ? "Target took no damage" : OutOfRange);

    internal void Score(Sequence sequence, CircletStrike hit, SkillMatch rank, Verdict verdict, string message) {
        sequence.Measure(new Measurement(DamageDealt, hit.Damage));
        result.Offer(sequence, rank, verdict, message);
    }
}
