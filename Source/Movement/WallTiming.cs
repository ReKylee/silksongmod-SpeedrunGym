using System;
using System.Collections.Generic;
using SpeedrunGym.Practice;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Movement;

internal enum WallBlock { Clear, OutOfReach, NoDirection, NonSlider, TooShort, DownDash, Locked }

internal readonly struct WallTakeoff(Interval? queue, Interval? wait, Interval? touch, Interval? cling, Interval? repress) {
    internal Interval? Queue { get; } = queue;
    internal Interval? Wait { get; } = wait;
    internal Interval? Touch { get; } = touch;
    internal Interval? Cling { get; } = cling;
    internal Interval? Repress { get; } = repress;
}

// Keep the takeoff separate from live contact. Hornet can reach the next wall before the peak.
internal sealed class WallTiming {
    private ContactSpan reach, contact, sliding;
    private bool approaching, pressingWall;
    private Pending<Interval?> accepted;
    private Pending<float?> early;
    private Tick lastEligible;
    private Tick? closed;
    private RepressWindow release;
    private Interval? heldCling, repress, gap;
    private Tick? launch;
    private WallTakeoff? rising;

    internal bool ReadReach, ReadCling, ReadRepress, AllowCloakless;
    internal bool NeedsContact => ReadReach || ReadCling;
    internal bool Enabled => NeedsContact || ReadRepress;
    internal bool Measuring => rising.HasValue;
    internal bool Launched(Tick now) => launch?.Frame == now.Frame;
    internal bool JustLeftReach(Tick now) => now.Within(closed, 200);
    private readonly List<TechniqueState> combined = [];
    internal void IncludeRepress(TechniqueState move) => combined.Add(move);
    private bool MergeCling => combined.Exists(move => move.Tracked);
    internal event Action? Configuring;

    internal void Configure() {
        ReadReach = ReadCling = ReadRepress = false;
        Configuring?.Invoke();
        if (!Enabled) Reset();
    }

    internal bool ShowRuler { get; set; }

    internal event Action? Approached, PressedWall, StartedCling, Released, Repressed;
    internal event Action? ReachLost, ContactLost, ReleaseLost;
    internal event Action<Interval, Interval, bool>? RepressMeasured;
    internal event Action<WallTakeoff>? TookOff;
    internal event Action<WallTakeoff, float?>? Peaked;
    internal event Action<WallBlock, bool>? Blocked;
    internal event Action<Interval>? OutsideReach;
    internal event Action<float>? Short;

    internal void ObserveContact(Tick now, bool touching, bool clinging, bool toward) {
        if (!touching && contact.Since.HasValue && !heldCling.HasValue) ContactLost?.Invoke();
        contact.Observe(now, touching);
        if (touching && toward && !pressingWall) PressedWall?.Invoke();
        pressingWall = touching && toward;
        if (clinging && !sliding.Since.HasValue) StartedCling?.Invoke();
        sliding.Observe(now, clinging);
    }

    internal void ObserveReach(Tick now, WallBlock reason, bool toward) {
        bool clear = reason == WallBlock.Clear;
        if (clear && toward && !approaching) Approached?.Invoke();
        approaching = clear && toward;
        if (clear) {
            lastEligible = now;
            closed = null;
        }
        else if (reach.Since.HasValue) {
            closed = now;
            if (!accepted.Active) ReachLost?.Invoke();
        }
        reach.Observe(now, clear);
    }

    internal void Queued(Tick now) {
        accepted.Set(now, reach.Duration(now));
        early.Clear();
    }

    internal void BeforeJump(Tick now, Edge jump, bool grounded, bool dashing, bool queued, bool buffered) {
        if (!queued) ClearQueue();
        if (repress.HasValue && (jump == Edge.Pressed || grounded || dashing || !queued && !buffered))
            FinishRepress(merged: false);
        if (grounded) ClearContact();
        if (grounded || dashing) {
            ClearInput();
            return;
        }
        if (jump == Edge.Pressed) heldCling = sliding.Duration(now);
        if (jump == Edge.Released) Released?.Invoke();
        bool waiting = release.Release.HasValue;
        if (!release.Observe(now, jump)) {
            if (waiting && !release.Release.HasValue) ReleaseLost?.Invoke();
            return;
        }
        gap = release.Gap;
        repress = release.Delay;
        Repressed?.Invoke();
        if (!heldCling.HasValue || !MergeCling)
            FinishRepress(merged: false, keepDelay: true);
    }

    private void FinishRepress(bool merged, bool keepDelay = false) {
        if (gap is { } span && repress is { } delay) RepressMeasured?.Invoke(delay, span, merged);
        gap = null;
        if (!keepDelay) repress = null;
    }

    internal bool Launch(Tick now, bool fromQueue) {
        launch = now;
        bool queued = fromQueue && accepted.Active;
        var jump = new WallTakeoff(queued ? accepted.Value : reach.Duration(now), queued ? now - accepted.At : null,
            contact.Duration(now), heldCling, repress);
        ShowRuler = false;
        TookOff?.Invoke(jump);
        FinishRepress(heldCling.HasValue && MergeCling);
        ClearContact();
        return Measuring || ShowRuler;
    }

    internal void MeasureRise(WallTakeoff jump) => rising = jump;

    internal void Peak(float? height) {
        if (rising is not { } jump) return;
        rising = null;
        Peaked?.Invoke(jump, height);
    }

    internal void ReleaseBuffer(bool queued, bool buffered) {
        if (!queued && !buffered && heldCling.HasValue) {
            if (!contact.Since.HasValue) ContactLost?.Invoke();
            heldCling = null;
        }
        if (queued) early.Clear();
        else ClearQueue();
    }

    private void ClearQueue() {
        if (!accepted.Active) return;
        if (!reach.Since.HasValue) ReachLost?.Invoke();
        accepted.Clear();
    }

    internal void Miss(Tick now, WallBlock block, float? distance, bool directionBlocked) {
        early.Clear();
        ReachLost?.Invoke();
        if (block == WallBlock.NoDirection || reach.Since.HasValue) Blocked?.Invoke(block, directionBlocked);
        else if (JustLeftReach(now)) OutsideReach?.Invoke(now - lastEligible);
        else if (block == WallBlock.OutOfReach) early.Set(now, distance);
        else if (block != WallBlock.Locked) Blocked?.Invoke(block, directionBlocked);
    }

    internal void SettleMiss(Tick now) {
        if (!early.Active) return;
        if (!early.Recent(now, 200)) {
            if (early.Value is { } distance) Short?.Invoke(distance);
        }
        else if (reach.Since is { } opened) OutsideReach?.Invoke(early.At - opened);
        else return;
        early.Clear();
    }

    private void ClearContact() {
        if (contact.Since.HasValue || sliding.Since.HasValue || heldCling.HasValue) ContactLost?.Invoke();
        if (reach.Since.HasValue || accepted.Active) ReachLost?.Invoke();
        sliding = reach = contact = default;
        approaching = pressingWall = false;
        accepted.Clear();
        early.Clear();
        heldCling = null;
        closed = null;
    }

    internal void ClearInput() {
        if (release.Release.HasValue) ReleaseLost?.Invoke();
        release.Reset();
    }

    internal void Reset() {
        rising = null;
        repress = gap = null;
        ClearContact();
        ClearInput();
        launch = null;
    }
}
