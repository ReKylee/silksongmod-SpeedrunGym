using System;
using System.Collections.Generic;
using R3;
using SpeedrunGym.Inputs;

namespace SpeedrunGym.Game;

/// <summary>
/// The game clock and Unity frame at one input edge or change in readiness.
/// </summary>
internal readonly record struct InputSample(double Time) {
    internal int Frame { get; } = UnityEngine.Time.frameCount;
}

/// <summary>
/// One measurement per control, shared by all the actions it can produce.
/// Only a pending transition that needs timing puts a control in the input update.
/// </summary>
internal sealed class InputTiming(Control.Key button, Func<InputUpdate, bool> ready,
    Func<InputUpdate, bool>? canHold = null) {
    private static readonly List<InputTiming> active = [];
    private int waiters;
    private InputSample? readyAt;
    private InputSample? pressedAt;
    private bool queueOpened;

    internal Control.Key Button => button;
    internal bool Active => waiters != 0;
    internal bool WaitingForQueue => Active && !queueOpened;
    internal static bool AnyActive => active.Count != 0;

    // Measure before multicasting so every technique receives the same confirmed event.
    internal Observable<T> Bind<T>(Observable<T> events) where T : InputEvent {
        T Measure(T action) {
            if (!Active) return action;
            // A queued action costs zero unless we saw the game accept that input earlier.
            if ((action.InputDelay is null || queueOpened) && readyAt is { } ready && pressedAt is { } press)
                action = action with {
                    InputDelay = GameTime.FromSeconds(Math.Max(0, press.Time - ready.Time)),
                    InputDelayFrames = Math.Max(0, press.Frame - ready.Frame)
                };
            Reset();
            return action;
        }

        return events.Select(Measure).Share();
    }

    internal void Watch(bool waiting) {
        if (waiting) {
            if (++waiters == 1) active.Add(this);
        } else if (--waiters == 0) {
            active.Remove(this);
            Reset();
        }
    }

    internal static void Read(InputUpdate update, HeroActions actions) {
        foreach (var input in active) input.Sample(update, actions);
    }

    private void Sample(InputUpdate update, HeroActions actions) {
        var control = button.Resolve(actions);
        Sample(update.Time, update.AcceptsInput && ready(update),
            control.IsPressed && (canHold?.Invoke(update) ?? true), control.WasPressed);
    }

    // A PlayMaker action can accept a queued press before ordinary control returns.
    // Preserve that first opportunity even if the player waits for ordinary input.
    internal void QueueChecked(double now, bool accepted) {
        if (!Active) return;
        if (!queueOpened) {
            readyAt = new InputSample(now);
            queueOpened = true;
        }
        if (accepted) pressedAt ??= new InputSample(now);
    }

    internal void Sample(double now, bool ready, bool held, bool pressed) {
        if (!Active) return;
        if (ready) readyAt ??= new InputSample(now);
        else if (!queueOpened) readyAt = null;
        if (pressed) pressedAt = new InputSample(now);
        else if (!held) pressedAt = null;
        else pressedAt ??= new InputSample(now);
    }

    internal void Reset() {
        readyAt = pressedAt = null;
        queueOpened = false;
    }

    internal static void ResetActive() {
        foreach (var input in active) input.Reset();
    }
}

internal readonly record struct InputUpdate(HeroController Hero, double Time, bool AcceptsInput,
    bool DashQueued, double CanThrowTime) {
    // The parameterless overload selects a tool and can play failure effects.
    internal bool CanCastSpear => Hero.CanThrowTool(false) && SpearReady(Hero, Time, CanThrowTime);

    internal static bool SpearReady(HeroController hero, double now, double canThrowTime) {
        if (now < canThrowTime || hero.playerData.silk < hero.playerData.SilkSkillCost) return false;
        var cooldown = hero.silkSpecialFSM?.FsmVariables.FindFsmFloat("Needle Throw Cooldown");
        return cooldown is not null && UnityEngine.Time.time >= cooldown.Value;
    }
}
