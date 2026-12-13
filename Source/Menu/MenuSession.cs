using System;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpeedrunGym.Source.Menu;

internal sealed class MenuSession : IDisposable {
    private readonly object inputBlocker = new();
    private GameObject? inputObject;
    private EventSystem? eventSystem;
    private EventSystem? previousEventSystem;
    private GameObject? previousSelection;
    private HeroController? inputOwner;
    private InputHandler? gameInput;
    private TimeManager.TimeControlInstance? timeControl;
    private bool disabledPreviousEventSystem;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private bool ownsCursor;
    private MenuInputState inputState;
    private bool disposed;

    internal bool IsOpen => inputState.IsOpen;
    internal bool BlocksGameInput => inputState.BlocksGameInput;
    internal bool AllowsMenuInput => inputState.AllowsMenuInput(Time.frameCount);

    internal void AdvanceFrame() {
        if (inputState.ShouldRelease(Time.frameCount)) ReleaseOwnership();
    }

    internal void Open() {
        if (disposed) throw new ObjectDisposedException(nameof(MenuSession));
        if (IsOpen) return;
        if (inputState.BlocksGameInput) ReleaseOwnership();
        CreateInputSystem();

        previousEventSystem = EventSystem.current;
        previousSelection = previousEventSystem ? previousEventSystem!.currentSelectedGameObject : null;
        previousCursorVisible = Cursor.visible;
        previousCursorLock = Cursor.lockState;
        ownsCursor = true;
        inputState.Open(Time.frameCount);

        try {
            // Release only this contribution so existing pause and slow motion survive closing.
            timeControl = TimeManager.CreateTimeControl(0f, TimeManager.TimeControlInstance.Type.Multiplicative);
            gameInput = InputHandler.UnsafeInstance;
            inputOwner = HeroController.UnsafeInstance;
            if (inputOwner) inputOwner!.AddInputBlocker(inputBlocker);

            if (previousEventSystem && previousEventSystem!.enabled) {
                previousEventSystem.enabled = false;
                disabledPreviousEventSystem = true;
            }
            eventSystem!.enabled = true;
            inputObject!.SetActive(true);
            EventSystem.current = eventSystem;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        } catch {
            ReleaseOwnership();
            throw;
        }
    }

    internal void Close() {
        if (!IsOpen) return;
        inputState.Close(Time.frameCount);
        // Stop menu events now; restore the game after this frame's close input expires.
        if (eventSystem) eventSystem!.enabled = false;
    }

    private void ReleaseOwnership() {
        // Clearing the action set also suppresses new presses on its next input tick.
        // A held close key must not immediately pause, submit or attack in the game.
        if (gameInput) gameInput!.inputActions?.ClearInputState();
        gameInput = null;
        if (inputOwner) {
            inputOwner!.ResetInputQueues();
            inputOwner.RemoveInputBlocker(inputBlocker);
        }
        inputOwner = null;
        timeControl?.Release();
        timeControl = null;
        RestoreInputSystem();

        if (ownsCursor) {
            bool restoreVisibility = Cursor.visible;
            if (Cursor.lockState == CursorLockMode.None) Cursor.lockState = previousCursorLock;
            if (restoreVisibility) Cursor.visible = previousCursorVisible;
            ownsCursor = false;
        }
        inputState.Release();
    }

    private void CreateInputSystem() {
        if (inputObject) return;
        inputObject = new GameObject("Speedrun Gym input");
        inputObject.SetActive(false);
        UnityEngine.Object.DontDestroyOnLoad(inputObject);
        eventSystem = inputObject.AddComponent<EventSystem>();
        var module = inputObject.AddComponent<StandaloneInputModule>();
        var input = inputObject.AddComponent<PracticeMenuInput>();
        input.Session = this;
        module.inputOverride = input;
    }

    private void RestoreInputSystem() {
        var current = EventSystem.current;
        bool ownedCurrent = !current || current == eventSystem;
        if (inputObject) inputObject!.SetActive(false);

        if (disabledPreviousEventSystem && previousEventSystem && !previousEventSystem!.enabled)
            previousEventSystem.enabled = true;

        if (ownedCurrent && previousEventSystem && previousEventSystem!.isActiveAndEnabled) {
            EventSystem.current = previousEventSystem;
            var selection = previousEventSystem.currentSelectedGameObject;
            if (!selection || selection == previousSelection)
                previousEventSystem.SetSelectedGameObject(
                    previousSelection && previousSelection!.activeInHierarchy ? previousSelection : null);
        } else if (current && current!.isActiveAndEnabled) {
            // Enabling the previous system must not take ownership from another open menu.
            EventSystem.current = current;
        }

        previousEventSystem = null;
        previousSelection = null;
        disabledPreviousEventSystem = false;
    }

    public void Dispose() {
        if (disposed) return;
        ReleaseOwnership();
        disposed = true;
        if (inputObject) UnityEngine.Object.Destroy(inputObject);
        inputObject = null;
        eventSystem = null;
    }
}

internal sealed class PracticeMenuInput : BaseInput {
    internal MenuSession? Session { private get; set; }

    private static bool CapturingShortcut =>
        SpeedrunGymPlugin.Instance && SpeedrunGymPlugin.Instance.MenuCapturesShortcut;

    private bool AllowsInput => Session?.AllowsMenuInput == true;

    public override bool GetMouseButtonDown(int button) => AllowsInput && base.GetMouseButtonDown(button);
    public override bool GetMouseButtonUp(int button) => AllowsInput && base.GetMouseButtonUp(button);
    public override bool GetMouseButton(int button) => AllowsInput && base.GetMouseButton(button);
    public override Vector2 mouseScrollDelta => AllowsInput ? base.mouseScrollDelta : Vector2.zero;

    public override float GetAxisRaw(string axisName) {
        if (!AllowsInput || CapturingShortcut) return 0f;
        return axisName switch {
            "Horizontal" => (Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f),
            "Vertical" => (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f),
            _ => 0f,
        };
    }

    public override bool GetButtonDown(string buttonName) {
        if (!AllowsInput || CapturingShortcut) return false;
        return buttonName switch {
            "Submit" => Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)
                || Input.GetKeyDown(KeyCode.Space),
            "Cancel" => Input.GetKeyDown(KeyCode.Escape),
            _ => false,
        };
    }
}

[HarmonyPatch(typeof(InputHandler), nameof(InputHandler.Update))]
internal static class PracticeMenuInputPatch {
    [HarmonyPrefix]
    private static bool BeforeGameInput() {
        var plugin = SpeedrunGymPlugin.Instance;
        if (!plugin) return true;
        plugin.UpdatePracticeMenuOnce();
        return !plugin.MenuCapturesInput;
    }
}
