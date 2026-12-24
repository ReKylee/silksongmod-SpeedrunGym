using SpeedrunGym.Gameplay;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using static SpeedrunGym.Inputs.Prompt;

namespace SpeedrunGym.Practice.Sequences;

internal sealed class SpearPractice {
    private static readonly Metric CastDelay = new("Cast");
    private static readonly Metric CastDirection = new("Movement at cast", "Neutral", "Move held");

    internal const string GroupName = "Silkspear", Icon = "Silk Spear";
    private const string Interrupted = "Let the spear release before cancelling.";

    internal PracticeSession Session { get; }
    internal Step<SpearCast> Cast { get; }
    internal SkillResult Result { get; } = new();

    internal SpearPractice(PracticeSession session) {
        Session = session;
        Cast = session.Sequence(requires: Ability.Silkspear).Start(session.Spear.CastStarted, Press(Session.Inputs.QuickCast));
        session.Spear.CastEnded.Settled += Result.Publish;
        session.Spear.CastBufferExpired.Settled += Result.Publish;
    }

    internal void Resolve(Sequence route, SpearCast cast, SkillMatch rank, string success) {
        if (cast.Released) Result.Offer(route, rank, Verdict.Observed, success);
        else Result.Offer(route, rank, Verdict.Missed, Interrupted);
    }

    internal void FollowUp(Technique.Builder technique, CastOrigin origin) {
        var requires = origin == CastOrigin.SprintAttack ? Ability.Silkspear | Ability.Dash : Ability.Silkspear;
        var casts = Session.Spear;
        var route = Session.Sequence(requires: requires);
        if (origin == CastOrigin.SprintAttack) route.SprintLeadIn(Session);
        route.On(casts.OpeningCancelled, source => {
            if (source == origin) route.CancelBranch();
        });
        var opening = route.Start(casts.CastOpening, origin == CastOrigin.Pogo ? Session.Inputs.Pogo.Prompts : [Press(Session.Inputs.Attack)]).If(source => source == origin);
        Variation(technique.Route("low", "Low"), opening, origin, low: true);
        Variation(technique.Route("rising", "Rising"), opening, origin, low: false);
    }

    private void Variation(Sequence route, Step<CastOrigin> opening, CastOrigin origin, bool low) {
        var casts = Session.Spear;
        bool afterPogo = origin == CastOrigin.Pogo;
        var move = low ? Release(Session.Inputs.Move) : Hold(Session.Inputs.Move);
        Prompt[] aim = afterPogo ? [Release(Session.Inputs.Down), With(Session.Inputs.Move, move.Cue)] : [move];
        var throwStep = route.From(opening)
            .When(casts.CastStarted, aim).If(cast => Matches(cast) && cast.Clear == true)
            .Then(casts.CastStarted, Press(Session.Inputs.QuickCast)).If(Matches)
            .Time(CastDelay, cast => cast.Delay, "Cast sooner.")
            .Collect(cast => cast.Neutral.HasValue ? new Measure(CastDirection, low ? 0 : 1) : null);
        route.On(casts.CastEnded, cast => {
            if (cast.Origin != origin) return;
            if (!route.Has(throwStep)) route.Cancel();
            else if (!cast.Released || !cast.Neutral.HasValue) Resolve(route, cast, SkillMatch.Combination, "Spear released");
            else Result.Offer(route, SkillMatch.Combination, null, low
                ? cast.Buffered ? "Low spear buffered" : "Low spear"
                : cast.Buffered ? "Rising spear buffered" : "Rising spear");
        });
        route.On(casts.CastBufferExpired, source => {
            if (source == origin) Result.Offer(route, SkillMatch.Combination, Verdict.Missed,
                "Cast later. The buffer expired.", "Cast later");
        });

        bool Matches(SpearCast cast) => cast.Origin == origin && (cast.Neutral ?? true) == low;
    }
}
