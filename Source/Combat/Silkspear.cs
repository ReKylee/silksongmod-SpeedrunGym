using System;
using System.Collections.Generic;
using SpeedrunGym.Attempts;
using SpeedrunGym.Inputs;
using SpeedrunGym.Practice;
using SpeedrunGym.Techniques;

namespace SpeedrunGym.Combat;

internal enum SpearWatch { Cast, Landing, Wall, Direction }

internal sealed class Silkspear {
    private readonly List<(TechniqueState Move, SpearWatch Watch, double Window)> observers = [];
    private Pending<SpearAttack> opening;
    private SpearAttack? source;
    private Tick? started, landing;
    private int? failedFrame;
    private double landingMs;
    private bool watchDirection, watchLanding;
    private SkillMatch result;

    internal SpearAttack Pogo { get; } = new();
    internal SpearAttack Sprint { get; } = new();
    internal event Action? Jumped, LandingExpired, Opened, OpeningCancelled, DirectionFailed, Cancelled;
    internal event Action<bool>? Sprinting;
    internal event Action? Started, Resolved, Contact, Recovered;

    internal bool Turning { get; private set; }
    internal bool Fired { get; private set; }
    internal bool Hit { get; private set; }
    internal bool AtWall { get; private set; }
    internal Interval? Offset { get; private set; }
    internal SpearCast? Input { get; private set; }
    internal bool WatchesOpeners => watchDirection || Pogo.Enabled || Sprint.Enabled;
    internal bool Enabled { get; private set; }
    internal bool WatchesSprint => Sprint.Enabled;
    internal bool WatchesWall { get; private set; }
    internal bool WatchingWall => Fired && WatchesWall;
    internal bool WatchingDirection => opening.Active && watchDirection;
    internal bool HasOpener => opening.Active;
    internal bool SprintAttack => opening.Active && opening.Value == Sprint;
    internal Watch Waiting => opening.Active ? opening.Value.Waiting : Watch.None;

    internal void WatchCast(TechniqueState move, SpearWatch watch = SpearWatch.Cast, double windowMs = 0) {
        observers.Add((move, watch, windowMs));
        Cancelled += move.Cancel;
    }

    internal void Configure() {
        Enabled = Pogo.Enabled || Sprint.Enabled;
        WatchesWall = watchDirection = watchLanding = false;
        landingMs = 0;
        foreach (var (move, watch, window) in observers) {
            if (!move.Active) continue;
            Enabled = true;
            WatchesWall |= watch == SpearWatch.Wall;
            if (watch == SpearWatch.Landing) {
                watchLanding = true;
                landingMs = Math.Max(landingMs, window);
            }
            watchDirection |= watch == SpearWatch.Direction;
        }
        if (!watchDirection) failedFrame = null;
        if (!watchLanding) landing = null;
        if (opening.Active && !opening.Value.Enabled) {
            if (watchDirection) opening.Value.Cancel();
            else CancelOpener();
        }
    }

    internal void OnSprint(bool sprinting) {
        if (!SprintAttack && source != Sprint) Sprinting?.Invoke(sprinting);
    }

    internal void OnSprintAttack(Tick now, bool contact) {
        if (!contact || !SprintAttack) Open(Sprint, now);
    }

    internal void OnSwing(Tick now) {
        if (!SprintAttack || opening.At.Frame != now.Frame) CancelOpener();
    }

    internal void OnDownAttack(Tick now) {
        if (!watchDirection && !Pogo.Enabled) CancelOpener();
        else if (!opening.Active || opening.Value != Pogo || opening.At.Frame != now.Frame) Open(Pogo, now);
    }

    internal void OnPogo(Tick now) {
        if (!watchDirection && !Pogo.Enabled) return;
        if (!opening.Active) Open(Pogo, now);
        else if (opening.Value == Pogo) opening.Set(now, Pogo);
    }

    private void Open(SpearAttack attack, Tick now) {
        CancelOpener();
        opening.Set(now, attack);
        attack.Begin(now);
        Opened?.Invoke();
    }

    internal void Observe(Tick now, ActionSample sample, bool selected, bool expired) =>
        opening.Value.Observe(now, sample, selected, expired);

    internal void Capture(Tick now, ActionSample input, bool neutral, bool clear) =>
        opening.Value.Capture(now, input, neutral, clear);

    internal void CancelOpener() {
        if (!opening.Active) return;
        opening.Value.Cancel();
        OpeningCancelled?.Invoke();
        opening.Clear();
    }

    internal void Expire(Tick now) {
        if (!opening.Active || opening.Recent(now, 1200)) return;
        opening.Value.Expire(now);
        CancelOpener();
    }

    internal void DirectionalInput(Tick now) => failedFrame = now.Frame;

    internal void FinishFrame(Tick now) {
        if (landing.HasValue && !now.Within(landing, landingMs)) {
            landing = null;
            if (!Offset.HasValue) LandingExpired?.Invoke();
        }
        // A successful cast later in the update supersedes tool selection failure.
        if (failedFrame is not { } frame || now.Frame <= frame) return;
        failedFrame = null;
        DirectionFailed?.Invoke();
    }

    internal void Start(Tick now, bool turning) {
        CancelThrow();
        Expire(now);
        started = now;
        Turning = turning;
        if (opening.Active) {
            source = opening.Value;
            opening.Clear();
            Input = source.Start();
        }
        if (Input is not { Clear: false }) failedFrame = null;
        if (now.Within(landing, landingMs)) Offset = now - landing;
        Started?.Invoke();
    }

    internal void OnJump() {
        if (!watchLanding) return;
        landing = null;
        Jumped?.Invoke();
    }

    internal void OnLanding(Tick now) {
        if (!watchLanding) return;
        landing = now;
        if (!Fired && now.Within(started, landingMs)) Offset = started - now;
    }

    internal void Match(TechniqueState move, MatchKind kind, string text, Measurements data = default) {
        if (Fired) {
            move.Confirm(Mark.Finish);
            result.Offer(move, kind, Verdict.Observed, text, data);
        }
        else result.Offer(move, kind, Verdict.Missed, "Let the spear release before cancelling.");
    }

    internal void WallResult(TechniqueState move, Verdict verdict, string text) =>
        result.Offer(move, MatchKind.Contact, verdict, text);

    internal void OnRelease() {
        if (!started.HasValue || Fired) return;
        Fired = true;
        Resolved?.Invoke();
        // Damage can interrupt recovery after the spear has already left Hornet's hand.
        source?.Release(Input);
    }

    internal void OnHit() {
        if (!WatchingWall || Hit) return;
        Hit = true;
        Contact?.Invoke();
    }

    internal void OnWall() {
        if (!WatchingWall || AtWall) return;
        AtWall = true;
        Contact?.Invoke();
    }

    internal void Recover() {
        if (!started.HasValue) return;
        if (Fired) {
            // Follow-ups publish on release. A later wall contact can still be useful.
            if (source?.Tracked == true) result = default;
            Recovered?.Invoke();
        }
        else if (source?.Tracked == true) source.Miss();
        else Resolved?.Invoke();
        result.Publish();
        CancelThrow();
    }

    internal void CancelThrow() {
        if (!started.HasValue) return;
        started = null;
        Fired = Turning = Hit = AtWall = false;
        if (!opening.Active) source?.Cancel();
        source = null;
        Input = null;
        Offset = null;
        result = default;
        Cancelled?.Invoke();
    }

    internal void Reset() {
        CancelThrow();
        CancelOpener();
        landing = null;
        failedFrame = null;
        LandingExpired?.Invoke();
        Sprint.Cancel();
        Pogo.Cancel();
    }
}
