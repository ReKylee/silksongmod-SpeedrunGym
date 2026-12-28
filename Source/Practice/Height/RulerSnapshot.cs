using System;
using SpeedrunGym.Techniques.Movement;

namespace SpeedrunGym.Movement;

internal enum WallHeightMode { Off, WithTiming, EveryWallJump, LinesOnly }
internal enum StepJumpMode { Off, EveryJump, OnlyStepjump, WarnNonStepjump }
internal enum RulerSide { Behind, FacingSide, Left, Right }

/// <summary>
/// Target height and allowed deviation in world units. Wall jumps use a single reference line.
/// </summary>
internal readonly record struct HeightReference(float Center, float Tolerance) {
    internal const float FullHeight = SprintJump.FullHeight;
    internal static readonly HeightReference Full = new(FullHeight, SprintJump.Tolerance);
    internal static readonly HeightReference Wall = new(FullHeight, 0);

    internal float Minimum => Math.Max(0, Center - Tolerance);
    internal float Maximum => Center + Tolerance;
}

/// <summary>
/// <see cref="Takeoff"/> is the world Y of the floor. Every marker is a height above that point.
/// Without a takeoff, the head and feet lines follow Hornet.
/// </summary>
internal readonly record struct RulerSnapshot {
    internal bool Visible { get; init; }
    internal bool Right { get; init; }
    internal bool Pinned { get; init; }
    internal bool ShowMeter { get; init; }
    internal bool Pogo { get; init; }
    internal float? Takeoff { get; init; }
    internal HeightReference? Target { get; init; }
    internal float? Peak { get; init; }
    internal float? Previous { get; init; }
    internal float? Cloak { get; init; }
}
