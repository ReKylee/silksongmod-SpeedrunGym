using System;
using SpeedrunGym.Configuration;
using SpeedrunGym.Game;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Movement;

/// <summary>
/// Combines the ruler setting with the walljump measurements requested by tracked techniques.
/// </summary>
internal readonly record struct WallPractice(WallHeightMode Mode, WallJumps Tracked) {
    internal bool Enabled => Tracked != WallJumps.None;

    internal static WallPractice Read(Settings settings) {
        var mode = settings.WallHeight.Value;
        if (mode is WallHeightMode.EveryWallJump or WallHeightMode.LinesOnly)
            return new(mode, WallJumps.All);

        var tracked = WallJumps.None;
        foreach (var technique in Catalog.All) {
            if (technique.MeasureWallJumps != WallJumps.None && settings[technique].Enabled.Value)
                tracked |= technique.MeasureWallJumps;
        }
        return new(mode, tracked);
    }

    internal bool Includes(WallJump launch) {
        var matches = WallJumps.None;
        if (launch.Queued || launch.ContactJump) matches |= WallJumps.Queued;
        if (launch.FromSlide) matches |= WallJumps.FromSlide;
        return (Tracked & (matches == WallJumps.None ? WallJumps.Other : matches)) != 0;
    }
}

/// <summary>
/// Collects the reports waiting for one launch. Resetting this value cancels them together.
/// </summary>
internal struct WallRise(WallJump launch) {
    internal WallJump? Launch { get; } = launch;
    private Action<float?>? reports;

    internal void After(WallJump jump, Action<float?> report) {
        if (ReferenceEquals(Launch, jump)) reports += report;
        else report(null);
    }

    internal void Finish(float? rise) {
        // A callback can start another flight. Release this one before calling back.
        var notify = reports;
        this = default;
        notify?.Invoke(rise);
    }
}
