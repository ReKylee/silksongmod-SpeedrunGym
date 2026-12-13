using System;
using System.Collections.Generic;

namespace SpeedrunGym.Coaching;

internal enum CircletTrigger { Float, DoubleJump }
internal enum CircletSide { Unknown, Left, Right }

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
    internal SawtoothOutcome(CoachVerdict verdict, string name, string correction) {
        Verdict = verdict;
        Name = name;
        Correction = correction;
    }

    internal CoachVerdict Verdict { get; }
    internal string Name { get; }
    internal string Correction { get; }
}

internal static class SawtoothEvaluation {
    internal static bool? LegacyTurnaroundAvailable(string version) =>
        Version.TryParse(version, out var parsed) ? parsed < new Version(1, 0, 28891) : null;

    internal static SawtoothOutcome Evaluate(SawtoothEvidence evidence) {
        string name = evidence.PogoStarted ? "Circlet pogo cancel"
            : evidence.Turned ? "Circlet turnaround"
            : evidence.Retriggered ? "Circlet retrigger"
            : evidence.Trigger == CircletTrigger.DoubleJump ? "Double jump circlet" : "Float circlet";

        if (evidence.PogoStarted) {
            if (evidence.SameTarget && evidence.CircletDamaged && evidence.PogoDamaged)
                return new(CoachVerdict.Good, name, "Circlet and pogo both damaged the same target.");
            if (evidence.CircletDamaged && evidence.PogoDamaged)
                return new(CoachVerdict.Almost, name, "Both attacks dealt damage, but to different targets.");
            if (evidence.CircletDamaged)
                return new(CoachVerdict.Almost, name, "Circlet connected. Bring the down attack into the same target.");
            if (evidence.PogoDamaged)
                return new(CoachVerdict.Almost, name, "Pogo connected. Open the cloak closer to the target for Circlet.");
        } else if (evidence.Turned && evidence.CircletDamaged) {
            if (evidence.LegacyTurnaroundAvailable != true)
                return new(CoachVerdict.Observed, name, evidence.LegacyTurnaroundAvailable == false
                    ? "Circlet connected. The extra turnaround hit was patched in 1.0.28891."
                    : "Circlet connected. This game version's extra turnaround hit is not verified.");
            if (evidence.BothSidesSameTarget && evidence.BothSidesAndNeedleSameTarget)
                return new(CoachVerdict.Good, name, "Both circlet sides and the needle damaged the same target.");
            if (evidence.BothSidesSameTarget)
                return new(CoachVerdict.Almost, name, "Both circlet sides hit. Add the needle follow-up.");
            return new(CoachVerdict.Almost, name, "Only one circlet side hit. Turn while the slash is active.");
        } else if (evidence.CircletDamaged) {
            return new(CoachVerdict.Good, name, evidence.Retriggered
                ? "The next circlet slash activated and dealt damage."
                : "Circlet activated and dealt damage.");
        }

        return evidence.ContactWithoutDamage
            ? new(CoachVerdict.Observed, name, "Contact was recorded without health damage. Check the target's vulnerable phase.")
            : new(CoachVerdict.Missed, name, evidence.PogoStarted
                ? "Neither attack dealt damage. Bring the cloak and down attack into range."
                : "Circlet activated without a damaging hit. Open the cloak closer to the target.");
    }
}
