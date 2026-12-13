using System;
using System.Collections.Generic;

namespace SpeedrunGym.Coaching;

internal enum CircletTrigger { Float, DoubleJump }
internal enum CircletSide { Unknown, Left, Right }
internal enum CircletTechnique { Float, DoubleJump, Pogo, Turnaround, Retrigger }

internal sealed class SawtoothHits {
    private readonly HashSet<int> circletTargets = new();
    private readonly HashSet<int> pogoTargets = new();
    private readonly HashSet<int> needleTargets = new();
    private readonly HashSet<int> leftTargets = new();
    private readonly HashSet<int> rightTargets = new();

    internal int CircletDamage { get; private set; }
    internal bool ContactWithoutDamage { get; private set; }
    internal bool CircletDamaged => circletTargets.Count > 0;
    internal bool PogoDamaged => pogoTargets.Count > 0;
    internal bool BothAttacksSameTarget => circletTargets.Overlaps(pogoTargets);
    internal bool BothSidesSameTarget => leftTargets.Overlaps(rightTargets);
    internal bool BothSidesAndNeedleSameTarget {
        get {
            foreach (int target in leftTargets)
                if (rightTargets.Contains(target) && needleTargets.Contains(target)) return true;
            return false;
        }
    }

    internal void RecordCirclet(int target, int damage, CircletSide side) {
        if (damage <= 0) {
            ContactWithoutDamage = true;
            return;
        }
        CircletDamage += damage;
        circletTargets.Add(target);
        if (side == CircletSide.Left) leftTargets.Add(target);
        if (side == CircletSide.Right) rightTargets.Add(target);
    }

    internal void RecordNeedle(int target, int damage, bool pogo) {
        if (damage <= 0) {
            ContactWithoutDamage = true;
            return;
        }
        (pogo ? pogoTargets : needleTargets).Add(target);
    }

    internal void Clear() {
        CircletDamage = 0;
        ContactWithoutDamage = false;
        circletTargets.Clear();
        pogoTargets.Clear();
        needleTargets.Clear();
        leftTargets.Clear();
        rightTargets.Clear();
    }
}

internal readonly struct SawtoothEvidence {
    internal SawtoothEvidence(CircletTrigger trigger, bool pogoStarted, bool circletDamaged,
        bool pogoDamaged, bool sameTarget, bool contactWithoutDamage, bool turned,
        bool bothSidesAndNeedleSameTarget, bool bothSidesSameTarget, bool? legacyTurnaroundAvailable,
        bool retriggered) {
        Trigger = trigger;
        PogoStarted = pogoStarted;
        CircletDamaged = circletDamaged;
        PogoDamaged = pogoDamaged;
        SameTarget = sameTarget;
        ContactWithoutDamage = contactWithoutDamage;
        Turned = turned;
        BothSidesAndNeedleSameTarget = bothSidesAndNeedleSameTarget;
        BothSidesSameTarget = bothSidesSameTarget;
        LegacyTurnaroundAvailable = legacyTurnaroundAvailable;
        Retriggered = retriggered;
    }

    internal CircletTrigger Trigger { get; }
    internal bool PogoStarted { get; }
    internal bool CircletDamaged { get; }
    internal bool PogoDamaged { get; }
    internal bool SameTarget { get; }
    internal bool ContactWithoutDamage { get; }
    internal bool Turned { get; }
    internal bool BothSidesAndNeedleSameTarget { get; }
    internal bool BothSidesSameTarget { get; }
    internal bool? LegacyTurnaroundAvailable { get; }
    internal bool Retriggered { get; }
}

internal readonly struct SawtoothOutcome {
    internal SawtoothOutcome(CoachVerdict verdict, CircletTechnique technique, string correction) {
        Verdict = verdict;
        Technique = technique;
        Correction = correction;
    }

    internal CoachVerdict Verdict { get; }
    internal CircletTechnique Technique { get; }
    internal string TechniqueId => Technique switch {
        CircletTechnique.Pogo => "sawtooth-pogo",
        CircletTechnique.Turnaround => "sawtooth-turnaround",
        CircletTechnique.Retrigger => "sawtooth-retrigger",
        CircletTechnique.DoubleJump => "sawtooth-double-jump",
        _ => "sawtooth-float",
    };
    internal string Name => Technique switch {
        CircletTechnique.Pogo => "Circlet pogo cancel",
        CircletTechnique.Turnaround => "Circlet turnaround",
        CircletTechnique.Retrigger => "Circlet retrigger",
        CircletTechnique.DoubleJump => "Double jump circlet",
        _ => "Float circlet",
    };
    internal string Correction { get; }
}

internal static class SawtoothEvaluation {
    internal static bool? LegacyTurnaroundAvailable(string version) =>
        Version.TryParse(version, out var parsed) ? parsed < new Version(1, 0, 28891) : null;

    internal static SawtoothOutcome Evaluate(SawtoothEvidence evidence) {
        var technique = evidence.PogoStarted ? CircletTechnique.Pogo
            : evidence.Turned ? CircletTechnique.Turnaround
            : evidence.Retriggered ? CircletTechnique.Retrigger
            : evidence.Trigger == CircletTrigger.DoubleJump ? CircletTechnique.DoubleJump : CircletTechnique.Float;

        if (evidence.PogoStarted) {
            if (evidence.SameTarget && evidence.CircletDamaged && evidence.PogoDamaged)
                return new(CoachVerdict.Good, technique, "Circlet and pogo hit the same target");
            if (evidence.CircletDamaged && evidence.PogoDamaged)
                return new(CoachVerdict.Almost, technique, "Aim both hits at the same target.");
            if (evidence.CircletDamaged)
                return new(CoachVerdict.Almost, technique, "Bring the down attack into range.");
            if (evidence.PogoDamaged)
                return new(CoachVerdict.Almost, technique, "Open the cloak closer to the target.");
        } else if (evidence.Turned && evidence.CircletDamaged) {
            if (evidence.LegacyTurnaroundAvailable != true)
                return new(CoachVerdict.Observed, technique, evidence.LegacyTurnaroundAvailable == false
                    ? "Extra turnaround hit patched in 1.0.28891"
                    : "Turnaround behavior unverified on this version");
            if (evidence.BothSidesSameTarget && evidence.BothSidesAndNeedleSameTarget)
                return new(CoachVerdict.Good, technique, "Both sides and needle connected");
            if (evidence.BothSidesSameTarget)
                return new(CoachVerdict.Almost, technique, "Add the needle follow-up.");
            return new(CoachVerdict.Almost, technique, "Turn while the slash is active.");
        } else if (evidence.CircletDamaged) {
            return new(CoachVerdict.Good, technique, evidence.Retriggered ? "Retrigger connected" : "Circlet connected");
        }

        return evidence.ContactWithoutDamage
            ? new(CoachVerdict.Observed, technique, "Target took no health damage")
            : new(CoachVerdict.Missed, technique, evidence.PogoStarted
                ? "Move both attacks into range."
                : "Open the cloak closer to the target.");
    }
}
