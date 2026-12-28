using System;
using UnityEngine;
using UnityEngine.EventSystems;
using static SpeedrunGym.Display.Widgets;

namespace SpeedrunGym.Journal;

/// <summary>
/// Suspends the game's event system while the journal has focus. Closing the journal
/// restores the previous selection, cursor and time scale, including an existing game pause.
/// </summary>
internal sealed class JournalInput : IDisposable {
    private readonly object blocker = new();
    private readonly EventSystem events;
    private readonly JournalKeys keys;
    private TimeManager.TimeControlInstance? pause;
    private HeroController? hero;
    private InputHandler? input;
    private EventSystem? previous;
    private GameObject? selection;
    private bool resumeEvents;
    private bool cursorVisible;
    private CursorLockMode lockMode;
    private int? closingFrame;

    internal bool Active { get; private set; }
    internal GameObject? Selected => keys.Selected;

    internal JournalInput(RectTransform canvas, RectTransform window, ShortcutEditor shortcuts) {
        var host = Box(canvas, "Journal input");
        host.SetVisible(false);
        events = host.gameObject.AddComponent<EventSystem>();
        keys = host.gameObject.AddComponent<JournalKeys>();
        keys.Window = window;
        keys.Shortcuts = shortcuts;
        host.gameObject.AddComponent<StandaloneInputModule>().inputOverride = keys;
    }

    internal void Acquire() {
        previous = EventSystem.current;
        selection = previous ? previous!.currentSelectedGameObject : null;
        resumeEvents = previous && previous!.enabled;
        cursorVisible = Cursor.visible;
        lockMode = Cursor.lockState;
        Active = true;
        try {
            pause = TimeManager.CreateTimeControl(0, TimeManager.TimeControlInstance.Type.Multiplicative);
            hero = HeroController.UnsafeInstance;
            input = InputHandler.UnsafeInstance;
            if (hero) hero!.AddInputBlocker(blocker);
            if (resumeEvents) previous!.enabled = false;
            keys.OpenFrame = Time.frameCount;
            events.SetVisible(true);
            EventSystem.current = events;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        } catch {
            Release();
            throw;
        }
    }

    /// <summary>
    /// Keep the game blocked until the next frame. Otherwise the same button can close
    /// the journal and select an item on the pause menu underneath it.
    /// </summary>
    internal void Close() {
        closingFrame = Time.frameCount;
        if (events) events.SetVisible(false);
    }

    internal void Advance() {
        if (closingFrame is { } frame && frame != Time.frameCount) Release();
    }

    private void Release() {
        if (!Active) return;
        Active = false;
        closingFrame = null;
        try {
            if (input) input!.inputActions?.ClearInputState();
            if (hero) hero!.ResetInputQueues();
        } finally {
            try {
                if (hero) hero!.RemoveInputBlocker(blocker);
            } finally {
                hero = null;
                input = null;
                try { pause?.Release(); }
                finally {
                    pause = null;
                    RestoreFocus();
                }
            }
        }
    }

    private void RestoreFocus() {
        var current = EventSystem.current;
        bool ownsFocus = !current || current == events;
        if (events) events.SetVisible(false);
        if (resumeEvents && previous) previous!.enabled = true;
        if (ownsFocus) {
            if (previous && previous!.isActiveAndEnabled) {
                EventSystem.current = previous;
                if (!previous.currentSelectedGameObject && selection && selection!.activeInHierarchy)
                    previous.SetSelectedGameObject(selection);
            }
            if (Cursor.lockState == CursorLockMode.None) Cursor.lockState = lockMode;
            if (Cursor.visible) Cursor.visible = cursorVisible;
        } else if (current && current!.isActiveAndEnabled) {
            EventSystem.current = current;
        }
        previous = null;
        selection = null;
    }

    public void Dispose() => Release();
}
