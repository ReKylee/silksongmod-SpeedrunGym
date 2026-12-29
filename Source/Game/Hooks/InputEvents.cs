using R3;
using InControl;
using UnityEngine;
using InputState = (HeroActions? Actions, HeroControllerStates? State);

namespace SpeedrunGym.Game.Hooks;

internal static class InputEvents {
    private static bool sampleNextUpdate;
    private static System.Action? reset;

    internal static void Reset() => reset?.Invoke();

    // InControl commits all bound actions before OnUpdate. It clears OnUpdate on reset.
    private static readonly Observable<InputState> updates = Observable.Create<InputState>(observer => {
        HeroActions? current = null;
        void Read(ulong tick, float _) {
            var actions = InputHandler.UnsafeInstance?.inputActions;
            // UpdateTick is the last change to any binding. The first opportunity
            // to repress a button can be a tick where nothing changed.
            if (current == actions && actions?.UpdateTick != tick && !sampleNextUpdate) return;
            current = actions;
            sampleNextUpdate = false;
            // Hitstop can set timeScale to zero while the game still accepts input.
            // Pauses and the journal's input blocker only update the button baseline.
            var hero = HeroController.UnsafeInstance;
            var state = hero && hero.cState is { isPaused: false } && !hero.IsPaused() && !hero.IsInputBlocked()
                ? hero.cState : null;
            observer.OnNext((actions, state));
        }

        void Connect() {
            InputManager.OnUpdate -= Read;
            InputManager.OnUpdate += Read;
            current = null;
            observer.OnNext(default);
        }

        // A restore can keep the same action set. Forget pre-restore releases
        // and use the current button states as the baseline for the next tick.
        reset = () => {
            sampleNextUpdate = false;
            current = InputHandler.UnsafeInstance?.inputActions;
            observer.OnNext((current, null));
        };
        InputManager.OnSetupCompleted += Connect;
        if (InputManager.IsSetup) InputManager.OnUpdate += Read;
        return Disposable.Create(() => {
            reset = null;
            InputManager.OnSetupCompleted -= Connect;
            InputManager.OnUpdate -= Read;
        });
    }).Share();

    // HeroJump clears Jump inside the game update. Comparing committed samples still catches
    // a release on the very next update, even when InControl's WasReleased flag was cleared.
    internal static Observable<ButtonChange> Observe(System.Func<HeroActions, bool> held, Observable<Landing>? landings) =>
        Observable.Create<ButtonChange>(observer => {
            var previous = InputHandler.UnsafeInstance?.inputActions;
            bool down = previous is not null && held(previous);
            ulong? afterTick = null;
            InputSample? availableAt = null;
            void WaitForInput(ulong tick) {
                afterTick = tick;
                availableAt = null;
                sampleNextUpdate = true;
            }

            var input = updates.Subscribe(sample => {
                var (actions, state) = sample;
                bool pressed = actions is not null && held(actions);
                if (actions != previous || state is null || actions is null) {
                    previous = actions;
                    down = pressed;
                    afterTick = null;
                    availableAt = null;
                    return;
                }

                // The first input update after release or landing costs no time, even on a slow frame.
                var tick = InputManager.CurrentTick;
                if (tick > afterTick) {
                    availableAt = new InputSample(Time.timeAsDouble);
                    afterTick = null;
                }
                if (pressed == down) return;
                down = pressed;
                if (!pressed) WaitForInput(tick);

                var now = Time.timeAsDouble;
                var ready = pressed && availableAt?.Time <= now ? availableAt : null;
                // During a Stepjump the floor can still touch Hornet as she rises.
                observer.OnNext(new ButtonChange(now, tick, pressed,
                    state.onGround && !state.jumping, state.dashing || state.airDashing) {
                    SprintHeld = Control.Sprint.IsHeld(actions),
                    InputDelay = ready is { } start ? GameTime.FromSeconds(now - start.Time) : null,
                    InputDelayFrames = Time.frameCount - ready?.Frame
                });
            }, observer.OnErrorResume, observer.OnCompleted);
            if (landings == null) return input;
            var landing = landings.Subscribe(_ => WaitForInput(InputManager.CurrentTick),
                observer.OnErrorResume, observer.OnCompleted);
            return Disposable.Combine(input, landing);
        }).Share();
}
