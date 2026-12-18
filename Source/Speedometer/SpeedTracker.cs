using System;

namespace SpeedrunGym.Source.Speedometer;

internal enum SpeedMeasurement {
    Horizontal,
    Total,
}

internal struct SpeedTracker {
    private float currentHorizontal;
    private float currentTotal;
    private float topHorizontal;
    private float topTotal;

    internal bool Observe(float velocityX, float velocityY) {
        double x = velocityX;
        double y = velocityY;
        double total = Math.Sqrt(x * x + y * y);
        if (double.IsNaN(total) || double.IsInfinity(total) || total > float.MaxValue) return false;

        currentHorizontal = Math.Abs(velocityX);
        currentTotal = (float)total;
        topHorizontal = Math.Max(topHorizontal, currentHorizontal);
        topTotal = Math.Max(topTotal, currentTotal);
        return true;
    }

    internal readonly float Current(SpeedMeasurement measurement) =>
        measurement == SpeedMeasurement.Total ? currentTotal : currentHorizontal;

    internal readonly float Top(SpeedMeasurement measurement) =>
        measurement == SpeedMeasurement.Total ? topTotal : topHorizontal;

    internal void ClearCurrent() {
        currentHorizontal = 0;
        currentTotal = 0;
    }

    internal void ResetTop() {
        topHorizontal = 0;
        topTotal = 0;
    }
}
