using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

internal enum Barrier { Wall, Low, High, Overhang, Short, Blocked, Conveyor, Clamber, Body }

internal readonly struct Obstacle(Barrier kind, float? gap = null, bool accelerating = false) {
    internal Barrier Kind { get; } = kind;
    internal float? Gap { get; } = gap;
    internal bool Accelerating { get; } = accelerating;
}

internal sealed class MantleSkip(PracticeSession session) {
    private const Technique Key = Technique.Vault;
    private Obstacle? obstacle;

    internal void Begin() {
        obstacle = null;
        session.Progress.Confirm(Key, Mark.Ready);
    }

    internal void Reset() {
        obstacle = null;
        session.Progress.Cancel(Key);
    }

    internal void Check(Obstacle? face, bool hit, bool blocked, bool conveyor, bool high) {
        obstacle = !hit ? face
            : blocked ? new Obstacle(Barrier.Clamber)
            : conveyor ? new Obstacle(Barrier.Conveyor)
            : high ? face ?? new Obstacle(Barrier.Body)
            : null;
    }

    internal void Lift(float? clearance) {
        session.Progress.Confirm(Key, Mark.Finish);
        if (clearance is not { } height) {
            session.Report(Key, Verdict.Observed, "Mantle skip confirmed");
            return;
        }
        bool cleared = height >= 0;
        session.Report(Key, cleared ? Verdict.Good : Verdict.Almost,
            cleared ? "Ledge cleared" : "Approach the ledge slightly higher.", new(new Measure(Metric.Distance, height)));
    }

    internal void End(bool mantled) {
        session.Progress.Cancel(Key);
        if (obstacle is not { } face || face.Kind == Barrier.Wall) return;
        bool blocked = face.Kind is Barrier.Blocked or Barrier.Conveyor or Barrier.Clamber or Barrier.Body;
        string cue = face.Kind switch {
            Barrier.Low => "Approach the ledge slightly higher.",
            Barrier.High => "Approach lower to meet the ledge.",
            Barrier.Overhang => "Approach higher to clear the overhang.",
            Barrier.Short when mantled && face.Accelerating => "Dash earlier to reach the ledge.",
            Barrier.Short => "Dash closer to the ledge.",
            Barrier.Conveyor => "This conveyor blocks the vault.",
            Barrier.Clamber => "Vaulting is blocked here.",
            Barrier.Body => "An obstacle blocks the vault at body height.",
            _ => "This ledge blocks the vault.",
        };
        session.Report(Key, blocked ? Verdict.Observed : Verdict.Missed, cue,
            new(face.Gap is { } distance ? new Measure(Metric.Distance, distance) : null));
    }
}
