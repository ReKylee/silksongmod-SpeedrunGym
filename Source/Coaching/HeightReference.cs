using System;

namespace SpeedrunGym.Coaching;

internal enum HeightComparison {
    Below,
    Within,
    Above,
}

// A measured range, including the position uncertainty between physics samples.
internal readonly struct HeightReference(double height, double uncertainty) {
    internal double Minimum { get; } = Math.Max(0, height - uncertainty);
    internal double Maximum { get; } = height + uncertainty;

    internal HeightComparison Compare(double measuredHeight) => measuredHeight < Minimum
        ? HeightComparison.Below : measuredHeight > Maximum ? HeightComparison.Above : HeightComparison.Within;

    internal static HeightReference? FromCompletedPogo(
        double verticalTravel, double uncertainty, double elapsedSeconds,
        double nativeDurationSeconds, double sampleSeconds, bool finishedAboveFloor, bool nativeTimerCompleted
    ) {
        if (!finishedAboveFloor || !nativeTimerCompleted || !IsPositiveFinite(verticalTravel) || !IsPositiveFinite(nativeDurationSeconds)
            || !IsPositiveFinite(sampleSeconds) || !IsPositiveFinite(uncertainty) || uncertainty >= verticalTravel
            || double.IsNaN(elapsedSeconds) || double.IsInfinity(elapsedSeconds)) return null;

        // A collision or another action may call FinishDownspike before its timer ends.
        // Long stalls are also unsuitable as a reference for an uninterrupted pogo.
        if (elapsedSeconds + 0.00001 < nativeDurationSeconds - sampleSeconds
            || elapsedSeconds > nativeDurationSeconds + sampleSeconds * 2 + 0.00001) return null;
        return new HeightReference(verticalTravel, uncertainty);
    }

    internal static HeightReference? FromFullHoldJump(
        double peakHeight, double uncertainty, bool heldThroughPeak, bool uninterrupted
    ) => heldThroughPeak && uninterrupted && IsPositiveFinite(peakHeight) && IsPositiveFinite(uncertainty) && uncertainty < peakHeight
        ? new HeightReference(peakHeight, uncertainty) : null;

    private static bool IsPositiveFinite(double value) => value > 0 && !double.IsNaN(value) && !double.IsInfinity(value);
}

internal struct PogoPhaseTimer {
    private const double Tolerance = 0.00001;
    private double? previous;
    private int direction;
    private bool invalidated;
    internal double? RemainingSeconds { get; private set; }
    internal readonly bool Completed => RemainingSeconds is <= Tolerance;

    internal void Observe(double value, double duration) {
        if (invalidated) return;
        if (duration <= 0 || double.IsNaN(duration) || double.IsInfinity(duration)
            || double.IsNaN(value) || double.IsInfinity(value)) {
            invalidated = true;
            RemainingSeconds = null;
            return;
        }
        if (previous is { } previousValue && (direction == 1 && value < previousValue - Tolerance
            || direction == -1 && value > previousValue + Tolerance)) {
            invalidated = true;
            RemainingSeconds = null;
            return;
        }
        if (direction == 0) {
            if (Math.Abs(value) <= Tolerance && previous is null) direction = 1;
            else if (Math.Abs(value - duration) <= Tolerance && previous is null) direction = -1;
            else if (previous is { } prior && Math.Abs(value - prior) > Tolerance)
                direction = value > prior ? 1 : -1;
        }
        previous = value;
        RemainingSeconds = direction == 1 ? duration - value : direction == -1 ? value : null;
    }
}
