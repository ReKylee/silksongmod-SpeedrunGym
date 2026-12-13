using SpeedrunGym.Coaching;
using Xunit;

namespace SpeedrunGym.Tests;

public sealed class SawtoothTests {
    [Theory]
    [InlineData(0, false, false, false, "sawtooth-float")]
    [InlineData(1, false, false, false, "sawtooth-double-jump")]
    [InlineData(1, true, false, false, "sawtooth-pogo")]
    [InlineData(0, false, true, false, "sawtooth-turnaround")]
    [InlineData(0, false, false, true, "sawtooth-retrigger")]
    public void EachCircletVariantKeepsItsOwnPracticeHistory(int trigger,
        bool pogo, bool turned, bool retriggered, string expectedId) {
        var outcome = SawtoothEvaluation.Evaluate(new((CircletTrigger)trigger, pogo, true, true, true,
            false, turned, true, true, false, retriggered));

        Assert.Equal(expectedId, outcome.TechniqueId);
    }

    [Fact]
    public void DoubleJumpAndPogoWithoutDamageCannotSucceed() {
        var outcome = Evaluate(new SawtoothHits(), pogo: true);
        Assert.Equal(CoachVerdict.Missed, outcome.Verdict);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SameTargetComboAcceptsEitherDamageOrder(bool circletFirst) {
        var hits = new SawtoothHits();
        if (circletFirst) hits.RecordCirclet(71, 12, CircletSide.Left);
        hits.RecordNeedle(71, 9, pogo: true);
        if (!circletFirst) hits.RecordCirclet(71, 12, CircletSide.Right);

        Assert.Equal(CoachVerdict.Good, Evaluate(hits, pogo: true).Verdict);
    }

    [Fact]
    public void HittingDifferentEnemiesDoesNotCompleteASameTargetCombo() {
        var hits = new SawtoothHits();
        hits.RecordCirclet(71, 12, CircletSide.Left);
        hits.RecordNeedle(72, 9, pogo: true);

        Assert.Equal(CoachVerdict.Almost, Evaluate(hits, pogo: true).Verdict);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyOneDamagingAttackIsAnIncompleteCombo(bool circletOnly) {
        var hits = new SawtoothHits();
        if (circletOnly) hits.RecordCirclet(71, 12, CircletSide.Unknown);
        else hits.RecordNeedle(71, 9, pogo: true);

        Assert.Equal(CoachVerdict.Almost, Evaluate(hits, pogo: true).Verdict);
    }

    [Fact]
    public void ImmuneContactDoesNotInventATimingMistake() {
        var hits = new SawtoothHits();
        hits.RecordCirclet(71, 0, CircletSide.Right);

        Assert.Equal(CoachVerdict.Observed, Evaluate(hits, pogo: true).Verdict);
        Assert.False(hits.CircletDamaged);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public void PatchedOrUnknownVersionsNeverApproveTheLegacyTurnaround(bool? legacy) {
        var hits = LegacyComboHits();
        Assert.Equal(CoachVerdict.Observed, Evaluate(hits, turned: true, legacy: legacy).Verdict);
    }

    [Fact]
    public void LegacyTurnaroundNeedsBothSidesAndNeedleOnOneTarget() {
        Assert.Equal(CoachVerdict.Good, Evaluate(LegacyComboHits(), turned: true, legacy: true).Verdict);
        var splitTargets = new SawtoothHits();
        splitTargets.RecordCirclet(71, 12, CircletSide.Left);
        splitTargets.RecordCirclet(71, 12, CircletSide.Right);
        splitTargets.RecordCirclet(72, 12, CircletSide.Left);
        splitTargets.RecordNeedle(72, 9, pogo: false);

        Assert.Equal(CoachVerdict.Almost, Evaluate(splitTargets, turned: true, legacy: true).Verdict);
    }

    [Fact]
    public void DuplicateHitsFromOneSideDoNotCountAsBothSides() {
        var hits = new SawtoothHits();
        hits.RecordCirclet(71, 12, CircletSide.Left);
        hits.RecordCirclet(71, 12, CircletSide.Left);
        hits.RecordNeedle(71, 9, pogo: false);

        Assert.False(hits.BothSidesSameTarget);
        Assert.Equal(CoachVerdict.Almost, Evaluate(hits, turned: true, legacy: true).Verdict);
    }

    [Fact]
    public void ANewAttemptCannotBorrowDamageFromThePreviousOne() {
        var hits = LegacyComboHits();
        hits.RecordNeedle(71, 9, pogo: true);
        hits.Clear();
        hits.RecordNeedle(71, 9, pogo: true);

        Assert.Equal(0, hits.CircletDamage);
        Assert.Equal(CoachVerdict.Almost, Evaluate(hits, pogo: true).Verdict);
    }

    [Theory]
    [InlineData("1.0.28714", true)]
    [InlineData("1.0.28891", false)]
    [InlineData("1.0.30000", false)]
    [InlineData("unknown", null)]
    public void LegacyAvailabilityTracksTheDocumentedPatchBoundary(string version, bool? expected) {
        Assert.Equal(expected, SawtoothEvaluation.LegacyTurnaroundAvailable(version));
    }

    private static SawtoothHits LegacyComboHits() {
        var hits = new SawtoothHits();
        hits.RecordCirclet(71, 12, CircletSide.Left);
        hits.RecordCirclet(71, 12, CircletSide.Right);
        hits.RecordNeedle(71, 9, pogo: false);
        return hits;
    }

    private static SawtoothOutcome Evaluate(SawtoothHits hits, bool pogo = false,
        bool turned = false, bool? legacy = false) => SawtoothEvaluation.Evaluate(new(
            CircletTrigger.DoubleJump, pogo, hits.CircletDamaged, hits.PogoDamaged,
            hits.BothAttacksSameTarget, hits.ContactWithoutDamage, turned,
            hits.BothSidesAndNeedleSameTarget, hits.BothSidesSameTarget, legacy, retriggered: false));
}
