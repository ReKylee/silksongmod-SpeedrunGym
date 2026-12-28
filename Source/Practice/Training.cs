using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Game;
using SpeedrunGym.Inputs;
using SpeedrunGym.Movement;
using SpeedrunGym.Sequences;
using SpeedrunGym.Techniques;
using UnityEngine;

namespace SpeedrunGym.Practice;

/// <summary>
/// Each enabled sequence has one subscription. A pin follows that subscription or runs
/// the same pattern without assessments while tracking is off.
/// </summary>
internal sealed class Training(Settings settings, HeightGuide height) : IDisposable {
    private readonly Dictionary<Selection, StateMachine> active = [];
    private DisposableBag subscriptions;
    private SerialDisposableCore pinOnly;
    private StateMachine? pinned;
    private int confirmed;
    private double until;

    internal event Action<Result>? Recorded;
    internal History History { get; } = new();
    internal int Done => confirmed != 0 && Time.timeAsDouble <= until ? confirmed : 0;
    internal float Direction { get; private set; }

    /// <summary>
    /// The journal reads the current wait while the game is paused. A cancelled or expired
    /// sequence has no pending input, even if the player has yet to record an attempt.
    /// </summary>
    internal string? WaitingHint(Technique technique) {
        if (technique.WaitingHint is not { } describe) return null;
        foreach (var sequence in technique.Sequences) {
            if (active.TryGetValue(new Selection(technique, sequence), out var machine) && machine.Remaining is { } left)
                return describe(left);
        }
        return null;
    }

    internal void Configure() {
        // Let the shared wall attempt stream reconnect after the height guide's takeoff listener.
        pinOnly.Disposable = null;
        subscriptions.Clear();
        active.Clear();
        if (settings.Enabled.Value) {
            foreach (var selection in Settings.Choices()) {
                var options = settings[selection.Technique];
                if (!options.Enabled.Value) continue;
                var machine = new StateMachine(selection.Sequence.Length, true,
                    GameTime.Margin(options.MarginMs?.Value), GameTime.Margin(options.LandingMarginMs?.Value));
                subscriptions.Add(Listen(selection, machine));
                active.Add(selection, machine);
            }
        }
        SelectPin();
    }

    internal void SelectPin() {
        pinOnly.Disposable = null;
        pinned = null;
        confirmed = 0;
        if (settings.Pinned is not { } pin || active.TryGetValue(pin, out pinned)) return;
        pinned = new StateMachine(pin.Sequence.Length, false);
        pinOnly.Disposable = pin.Sequence.Pattern.Track(pinned).Subscribe(Highlight<Unit>, Log.Error, Log.Completed);
    }

    private IDisposable Listen(Selection entry, StateMachine machine) {
        void Observe<T>(Sequences.Progress<T> progress) {
            if (machine == pinned) Highlight(progress);
            if (progress.Outcome is not { } outcome) return;
            var result = new Result(entry.Technique, entry.Sequence, outcome, progress.Feedback);
            var attempts = History[entry.Technique];
            int slot = attempts.Append(result);
            if (progress.Match is WallJump jump)
                ReportAfterRise(jump, attempts, slot, result);
            else Report(result);
        }

        // Only a wall launch has a measurement that finishes after the last input.
        return entry.Sequence.Pattern is Pattern<WallJump> wall
            ? machine.Compile(wall).Subscribe(Observe<WallJump>, Log.Error, Log.Completed)
            : entry.Sequence.Pattern.Track(machine).Subscribe(Observe<Unit>, Log.Error, Log.Completed);
    }

    private void Highlight<T>(Sequences.Progress<T> progress) {
        confirmed = progress.IsComplete ? int.MaxValue : progress.Done;
        until = Time.timeAsDouble + (progress.IsComplete ? .5 : .8);
        Direction = InputHandler.SilentInstance?.inputActions is { } actions ? Control.Move.Read(actions) : 0;
    }

    private void ReportAfterRise(WallJump launch, AttemptHistory attempts, int slot, Result result) =>
        height.AfterRise(launch, rise => {
            var updated = rise is { } measured
                ? result with { Feedback = [.. result.Feedback, new Feedback.Height("Walljump rise", measured)] }
                : result;
            if (attempts.TryReplace(slot, result, updated)) Report(updated);
        });

    private void Report(Result result) {
        try { Recorded?.Invoke(result); }
        catch (Exception error) { Log.Error("Could not show practice feedback", error); }
    }

    internal void Reset(bool changingRoom = false) {
        foreach (var (entry, machine) in active)
            if (!changingRoom || !entry.Technique.CrossesRooms) machine.Reset();
        if (!changingRoom || settings.Pinned?.Technique.CrossesRooms != true) {
            confirmed = 0;
            if (pinOnly.Disposable != null) pinned?.Reset();
        }
        InputTiming.ResetActive();
    }

    public void Dispose() {
        subscriptions.Dispose();
        pinOnly.Dispose();
        active.Clear();
        pinned = null;
    }
}
