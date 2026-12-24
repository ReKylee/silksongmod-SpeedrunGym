using System;

namespace SpeedrunGym.Gameplay;

internal readonly struct HeightReference(double center, double tolerance) {
    internal const float FullHeight = 5.483998f;
    internal static readonly HeightReference Full = new(FullHeight, .04);
    internal static readonly HeightReference Wall = new(FullHeight, 0);

    internal double Center { get; } = center;
    internal double Minimum => Math.Max(0, Center - tolerance);
    internal double Maximum => Center + tolerance;
}
