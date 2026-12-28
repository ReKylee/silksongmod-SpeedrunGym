using System;
using SpeedrunGym.Game;

namespace SpeedrunGym.Techniques.Movement;

/// <summary>
/// All height comparisons use the launch that started the ascent, including when a
/// repress fires a second Jump callback before the apex.
/// </summary>
internal readonly record struct JumpRise(Jump Launch, Apex Peak) {
    internal const float FullHeight = 5.483998f;
    internal const float Tolerance = 0.04f;
    internal const float FullHeightMaximum = FullHeight + Tolerance;
    internal static readonly TimeSpan Window = TimeSpan.FromMilliseconds(1500);

    internal float Height => Peak.RiseFrom(Launch);
    internal float Gain => Height - FullHeight;
    internal bool BelowFullHeight => Height < FullHeight - Tolerance;
    internal bool AboveFullHeight => Height > FullHeightMaximum;
}
