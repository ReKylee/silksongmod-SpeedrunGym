using System;
using UnityEngine;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace SpeedrunGym.UI.Journal;

// Owns the game's input and time leases for one journal visit.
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
    private int? drainFrame;

    internal bool Active { get; private set; }

    internal JournalInput(ShortcutEditor shortcuts) {
        var host = new GameObject("Journal input");
        Object.DontDestroyOnLoad(host);
        host.SetActive(false);
        events = host.AddComponent<EventSystem>();
        keys = host.AddComponent<JournalKeys>();
        keys.Shortcuts = shortcuts;
        host.AddComponent<StandaloneInputModule>().inputOverride = keys;
    }

    internal void Acquire() {
        previous = EventSystem.current;
        selection = previous ? previous!.currentSelectedGameObject : null;
        cursorVisible = Cursor.visible;
        lockMode = Cursor.lockState;
        Active = true;
        try {
            pause = TimeManager.CreateTimeControl(0, TimeManager.TimeControlInstance.Type.Multiplicative);
            hero = HeroController.UnsafeInstance;
            input = InputHandler.UnsafeInstance;
            if (hero) hero!.AddInputBlocker(blocker);
            resumeEvents = previous && previous!.enabled;
            if (resumeEvents) previous!.enabled = false;
            keys.OpenFrame = Time.frameCount;
            events.gameObject.SetActive(true);
            EventSystem.current = events;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        } catch {
            Release();
            throw;
        }
    }

    internal void Close() {
        // Suppress the submit or close key for the remainder of this frame.
        drainFrame = Time.frameCount;
        events.gameObject.SetActive(false);
    }

    internal void Advance() {
        if (drainFrame is { } last && last != Time.frameCount) Release();
    }

    private void Release() {
        if (!Active) return;
        drainFrame = null;
        Active = false;
        try {
            if (input) input!.inputActions?.ClearInputState();
            if (hero) hero!.ResetInputQueues();
        } finally {
            try {
                if (hero) hero!.RemoveInputBlocker(blocker);
            } finally {
                hero = null;
                input = null;
                pause?.Release();
                pause = null;
                RestoreFocus();
            }
        }
    }

    private void RestoreFocus() {
        var current = EventSystem.current;
        bool owned = !current || current == events;
        if (events) events.gameObject.SetActive(false);
        if (resumeEvents && previous) previous!.enabled = true;
        if (owned && previous && previous!.isActiveAndEnabled) {
            EventSystem.current = previous;
            if (!previous.currentSelectedGameObject && selection && selection!.activeInHierarchy)
                previous.SetSelectedGameObject(selection);
        } else if (current && current!.isActiveAndEnabled) {
            EventSystem.current = current;
        }
        if (owned) {
            if (Cursor.lockState == CursorLockMode.None) Cursor.lockState = lockMode;
            if (Cursor.visible) Cursor.visible = cursorVisible;
        }
        previous = null;
        selection = null;
    }

    public void Dispose() {
        Release();
        if (events) Object.Destroy(events.gameObject);
    }
}

internal sealed class JournalKeys : BaseInput {
    internal ShortcutEditor Shortcuts = null!;
    internal int OpenFrame;
    private bool Ready => OpenFrame != Time.frameCount;
    private bool Navigate => Ready && !Shortcuts.Busy;

    public override bool GetMouseButton(int button) => Ready && base.GetMouseButton(button);
    public override bool GetMouseButtonUp(int button) => Ready && base.GetMouseButtonUp(button);
    public override bool GetMouseButtonDown(int button) => Ready && base.GetMouseButtonDown(button);
    public override Vector2 mouseScrollDelta => Ready ? base.mouseScrollDelta : Vector2.zero;

    public override float GetAxisRaw(string axisName) {
        if (!Navigate) return 0;
        return axisName switch {
            "Vertical" => Axis(KeyCode.UpArrow, KeyCode.DownArrow),
            "Horizontal" => Axis(KeyCode.RightArrow, KeyCode.LeftArrow),
            _ => 0
        };
    }

    private static float Axis(KeyCode positive, KeyCode negative) =>
        (Input.GetKey(positive) ? 1 : 0) - (Input.GetKey(negative) ? 1 : 0);

    public override bool GetButtonDown(string buttonName) =>
        Navigate && buttonName == "Submit" && (Input.GetKeyDown(KeyCode.Return)
            || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space));
}
