using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Configuration;
using SpeedrunGym.Game;
using SpeedrunGym.Movement;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques;
using SpeedrunGym.Techniques.Movement;

namespace SpeedrunGym.Practice;

/// <summary>
/// Owns one running recognizer per variation, shared by tracking, the pin and height notices.
/// Only tracking requests assessment, so a pin alone never writes to history.
/// </summary>
internal sealed class Training(Settings settings, HeightGuide height) : IDisposable {
    private readonly Dictionary<Selection, Active> active = [];
    private readonly DeadlineQueue deadlines = new();
    private Selection? pinned;

    internal bool Pending => deadlines.Pending;
    internal void Tick(double now) => deadlines.Tick(now);

    internal History History { get; } = new();
    internal JumpGains Gains { get; } = new(settings);
    internal event Action<int, bool>? PinProgress;

    private sealed class Active : IProgressListener, IDisposable {
        private readonly Training owner;
        private readonly Selection selection;
        private readonly IDisposable subscription;
        internal StateMachine Machine { get; }

        internal Active(Training owner, Selection selection, StateMachine machine) {
            this.owner = owner;
            this.selection = selection;
            Machine = machine;
            subscription = selection.Sequence.Pattern.Subscribe(machine, this);
        }

        public IDisposable Listen<T>(Observable<Sequences.Progress<T>> updates) =>
            updates.Subscribe(update => owner.Observe(selection, update), Log.Error, Log.Completed);

        public void Dispose() => subscription.Dispose();
    }

    private void Observe<T>(Selection entry, Sequences.Progress<T> progress) {
        if (pinned == entry) PinProgress?.Invoke(progress.Done, progress.IsComplete);
        var result = progress.Outcome is { } grade
            ? new Result(entry.Technique, entry.Sequence, grade, progress.Feedback)
            : null;
        if (progress.IsComplete && progress.Match is JumpRise jump)
            Gains.Observe(jump, result, entry.Technique);
        if (result == null) return;
        if (progress.Match is WallJump launch) height.AfterRise(launch, History.RecordWallJump(result));
        else History.Record(result);
    }

    /// <summary>
    /// A cancelled or expired attempt has no pending input. A pin alone has no journal hint.
    /// </summary>
    internal string? WaitingHint(Technique technique) {
        if (technique.WaitingHint is not { } describe) return null;
        foreach (var sequence in technique.Sequences) {
            if (active.TryGetValue(new(technique, sequence), out var run) &&
                run.Machine is { Graded: true, Remaining: { } left }) return describe(left);
        }
        return null;
    }

    /// <summary>
    /// Keep captures and deadlines unless the variation's scoring changed.
    /// A restored save also invalidates hook state held by the existing subscriptions.
    /// </summary>
    internal void Configure(bool reconnect = false) {
        var pin = settings.Pinned;
        if (reconnect) Disconnect();
        if (pinned != pin || reconnect) PinProgress?.Invoke(0, false);
        pinned = pin;

        foreach (var entry in Catalog.Choices) {
            var options = settings[entry.Technique];
            bool graded = settings.Enabled.Value && options.Enabled.Value;
            bool needed = graded || entry == pinned || Gains.Watches(entry.Technique);
            var margin = graded ? GameTime.Margin(options.MarginMs?.Value) : null;
            var landing = graded ? GameTime.Margin(options.LandingMarginMs?.Value) : null;

            if (active.TryGetValue(entry, out var run)) {
                if (needed && run.Machine.Uses(graded, margin, landing)) continue;
                active.Remove(entry);
                run.Dispose();
                if (entry == pinned) PinProgress?.Invoke(0, false);
            }
            if (needed) active.Add(entry, new Active(this, entry,
                new StateMachine(deadlines, entry.Sequence.Length, graded, margin, landing)));
        }
    }

    internal void Reset(bool changingRoom = false) {
        foreach (var (entry, run) in active)
            if (!changingRoom || entry.Technique.Rooms != RoomScope.AcrossExit) run.Machine.Reset();
        if (!changingRoom || pinned?.Technique.Rooms != RoomScope.AcrossExit) PinProgress?.Invoke(0, false);
        Gains.Reset();
    }

    public void Dispose() => Disconnect();

    private void Disconnect() {
        foreach (var run in active.Values) run.Dispose();
        active.Clear();
        Gains.Reset();
    }
}
